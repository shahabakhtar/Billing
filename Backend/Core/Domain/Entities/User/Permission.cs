using System.ComponentModel.DataAnnotations;

namespace Billing.Core.Domain.Entities;

public class Permission
{
    [Key]
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string ShortName { get; set; } = string.Empty;
    public string GroupName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public PermissionType PermissionType { get; set; } = PermissionType.Action;
    public PermissionGroup Group { get; set; }
    public Portal Portal { get; set; } = Portal.System;
    public string? ParentPermissionName { get; set; }
    public Permission? ParentPermission { get; set; }
    public List<Permission> ChildPermissions { get; set; } = [];
}

public static class Permissions
{
    public const string PlansRead = "read_plans";
    public const string PlansCreate = "create_plans";
    public const string PlansUpdate = "update_plans";
    public const string PlansPublish = "publish_plans";
    public const string PlansDelete = "delete_plans";

    public const string RegionsRead = "read_regions";
    public const string RegionsCreate = "create_regions";
    public const string RegionsUpdate = "update_regions";

    public const string GatewaysRead = "read_gateways";

    public const string ApplicationsRead = "read_applications";
    public const string ApplicationFeaturesDisable = "disable_application_features";
    public const string OrganizationsRead = "read_organizations";
    public const string OrganizationsCreate = "create_organizations";
    public const string CompanyProfileRead = "read_company_profile";
    public const string CompanyProfileUpdate = "update_company_profile";

    public const string SubscriptionsRead = "read_subscriptions";
    public const string SubscriptionsCreate = "create_subscriptions";
    public const string SubscriptionsUpdate = "update_subscriptions";

    public const string InvoicesRead = "read_invoices";
    public const string InvoicesCreate = "create_invoices";
    public const string PaymentsRecord = "record_payments";
    public const string InvoicesExtendDueDate = "extend_invoice_due_date";

    public const string EntitlementsRead = "read_entitlements";

    public const string UsersRead = "read_users";
    public const string UsersCreate = "create_users";
    public const string UsersUpdate = "update_users";
    public const string UsersDelete = "delete_users";

    public const string RolesRead = "read_roles";
    public const string RolesCreate = "create_roles";
    public const string RolesUpdate = "update_roles";
    public const string RolesDelete = "delete_roles";

    public static Permission[] PermissionSet() =>
    [
        #region Plans
        Item(PlansRead, "Plans", "Read", "Read Plans"),
        Item(PlansCreate, "Plans", "Create", "Create Plans", PlansRead),
        Item(PlansUpdate, "Plans", "Update", "Update Plans", PlansRead),
        Item(PlansPublish, "Plans", "Publish", "Publish Plans", PlansRead),
        Item(PlansDelete, "Plans", "Delete", "Delete Draft Plans", PlansRead),
        #endregion

        #region Regions
        Item(RegionsRead, "Regions", "Read", "Read Regions"),
        Item(RegionsCreate, "Regions", "Create", "Create Regions", RegionsRead),
        Item(RegionsUpdate, "Regions", "Update", "Update Regions", RegionsRead),
        #endregion

        #region Gateways
        Item(GatewaysRead, "Gateways", "Read", "Read Gateways"),
        #endregion

        #region Applications
        Item(ApplicationsRead, "Applications", "Read", "Read Applications"),
        Item(ApplicationFeaturesDisable, "Applications", "Disable features", "Disable and Enable Features", ApplicationsRead),
        #endregion

        #region Organizations
        Item(OrganizationsRead, "Organizations", "Read", "Read Organizations"),
        Item(OrganizationsCreate, "Organizations", "Create", "Create Organizations", OrganizationsRead),
        #endregion
        #region Company profile
        Item(CompanyProfileRead, "Company profile", "Read", "Read Company Profile"),
        Item(CompanyProfileUpdate, "Company profile", "Update", "Update Company Profile", CompanyProfileRead),
        #endregion
        #region Subscriptions
        Item(SubscriptionsRead, "Subscriptions", "Read", "Read Subscriptions"),
        Item(SubscriptionsCreate, "Subscriptions", "Create", "Create Subscriptions", SubscriptionsRead),
        Item(SubscriptionsUpdate, "Subscriptions", "Update", "Update Subscriptions", SubscriptionsRead),
        #endregion

        #region Invoices
        Item(InvoicesRead, "Invoices", "Read", "Read Invoices"),
        Item(InvoicesCreate, "Invoices", "Create", "Create Invoices", InvoicesRead),
        Item(PaymentsRecord, "Invoices", "Record payments", "Record Payments", InvoicesRead),
        Item(InvoicesExtendDueDate, "Invoices", "Extend due date", "Extend Invoice Due Date", InvoicesRead),
        #endregion

        #region Entitlements
        Item(EntitlementsRead, "Entitlements", "Read", "Read Entitlements"),
        #endregion

        #region Users
        Item(UsersRead, "Users", "Read", "Read Users"),
        Item(UsersCreate, "Users", "Create", "Create Users", UsersRead),
        Item(UsersUpdate, "Users", "Update", "Update Users", UsersRead),
        Item(UsersDelete, "Users", "Delete", "Delete Users", UsersRead),
        #endregion

        #region Roles
        Item(RolesRead, "Roles", "Read", "Read Roles"),
        Item(RolesCreate, "Roles", "Create", "Create Roles", RolesRead),
        Item(RolesUpdate, "Roles", "Update", "Update Roles", RolesRead),
        Item(RolesDelete, "Roles", "Delete", "Delete Roles", RolesRead)
        #endregion
    ];

    private static Permission Item(string name, string groupName, string shortName, string displayName, string? parent = null) => new()
    {
        Name = name,
        GroupName = groupName,
        Group = PermissionGroup.Billing,
        ShortName = shortName,
        DisplayName = displayName,
        PermissionType = PermissionType.Action,
        Portal = Portal.System,
        ParentPermissionName = parent
    };
}

public enum PermissionType
{
    None,
    Module,
    Feature,
    Action
}

public enum PermissionGroup
{
    None,
    Billing
}
