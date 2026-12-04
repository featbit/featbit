using Domain.AuditLogs;
using Domain.SemanticPatch;

namespace Application.AuditLogs;

public class AuditLogVm
{
    public string Id { get; set; }

    public string RefId { get; set; }

    public string RefType { get; set; }

    public string Operation { get; set; }

    public DataChange DataChange { get; set; }

    public string Comment { get; set; }

    public Guid CreatorId { get; set; }

    public string CreatorName { get; set; }

    public string CreatorEmail { get; set; }

    public DateTime CreatedAt { get; set; }

    public IEnumerable<Instruction> Instructions { get; set; }

    public AuditLogVm()
    {
    }

    public AuditLogVm(AuditLog auditLog)
    {
        Id = auditLog.Id.ToString();
        RefId = auditLog.RefId;
        RefType = auditLog.RefType;
        Operation = auditLog.Operation;
        DataChange = auditLog.DataChange;
        Comment = auditLog.Comment;
        CreatorId = auditLog.CreatorId;
        CreatedAt = auditLog.CreatedAt;
    }
}