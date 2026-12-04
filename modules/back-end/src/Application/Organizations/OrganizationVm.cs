using Domain.Organizations;

namespace Application.Organizations;

public class OrganizationVm
{
    public string Id { get; set; }

    public string Name { get; set; }

    public string Key { get; set; }

    public bool Initialized { get; set; }

    public string License { get; set; }

    public OrganizationPermissions DefaultPermissions { get; set; }
    
    public OrganizationSetting Settings { get; set; }

    public OrganizationVm()
    {
    }

    public OrganizationVm(Organization organization)
    {
        Id = organization.Id.ToString();
        Name = organization.Name;
        Key = organization.Key;
        Initialized = organization.Initialized;
        License = organization.License;
        DefaultPermissions = organization.DefaultPermissions ?? new OrganizationPermissions();
        Settings = organization.Settings ?? new OrganizationSetting();
    }
}