using Application.ReleaseHealth;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;
using Infrastructure.MQ;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Infrastructure.AppService;

public class MetricCollectionWorker(
    IServiceProvider serviceProvider,
    IDatabaseReadOnlyDetector readOnlyDetector,
    ILogger<MetricCollectionWorker> logger) : BackgroundService
{
    // the number of queries Azure Monitor lets one identity run at the same time
    private const int MaxConcurrentQueries = 5;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await DoWorkAsync(stoppingToken);
        }
    }

    private async Task DoWorkAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (await readOnlyDetector.IsReadOnlyAsync(cancellationToken))
            {
                return;
            }

            using var scope = serviceProvider.CreateScope();
            var due = await scope.ServiceProvider.GetRequiredService<MetricCollector>().GetDueAsync(DateTime.UtcNow);

            using var semaphore = new SemaphoreSlim(MaxConcurrentQueries);
            await Task.WhenAll(due.Select(x => CollectAsync(x, semaphore, cancellationToken)));

            // every round, so that each delete is small, and last, so that a failure here doesn't stop the collection
            var snapshots = scope.ServiceProvider.GetRequiredService<IMetricSnapshotService>();
            await snapshots.DeleteBeforeAsync(DateTime.UtcNow - MetricSnapshot.Retention);
        }
        catch (OperationCanceledException)
        {
            // ignore operation has been canceled exception
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error occurred while collecting metrics.");
        }
    }

    private async Task CollectAsync(DueMetric due, SemaphoreSlim semaphore, CancellationToken cancellationToken)
    {
        await semaphore.WaitAsync(cancellationToken);
        try
        {
            // queries run at the same time, and a db context can't be shared between them
            using var scope = serviceProvider.CreateScope();
            await scope.ServiceProvider.GetRequiredService<MetricCollector>().CollectAsync(due, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "{BindingId}: Error occurred while collecting a metric.", due.Binding.Id);
        }
        finally
        {
            semaphore.Release();
        }
    }
}
