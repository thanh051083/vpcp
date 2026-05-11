using VPCP.Core.Constants;
using FluentAssertions;

namespace VPCP.Tests.Unit;

public class AuditActionsTests
{
    [Fact]
    public void All_Array_Contains_All_Constants()
    {
        var fields = typeof(AuditActions)
            .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(f => f.FieldType == typeof(string) && f.Name != nameof(AuditActions.All))
            .Select(f => (string)f.GetValue(null)!)
            .ToList();

        AuditActions.All.Should().Contain(fields,
            "All array must include every defined action constant");
    }

    [Fact]
    public void All_Actions_Are_Unique()
    {
        AuditActions.All.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void All_Actions_Are_Vietnamese()
    {
        // Verify actions are in Vietnamese (contain Vietnamese characters or common Vietnamese words)
        foreach (var action in AuditActions.All)
        {
            action.Should().NotBeNullOrWhiteSpace();
            // At minimum they should not be English-style CamelCase
            action.Should().NotMatchRegex(@"^[A-Z][a-z]+[A-Z]",
                $"Action '{action}' looks like English CamelCase, should be Vietnamese");
        }
    }

    [Fact]
    public void Authentication_Actions_Exist()
    {
        AuditActions.Login.Should().NotBeNullOrEmpty();
        AuditActions.Logout.Should().NotBeNullOrEmpty();
        AuditActions.LoginFailed.Should().NotBeNullOrEmpty();
        AuditActions.AccountLockedOut.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void CRUD_Actions_Exist_For_All_Modules()
    {
        // Users
        AuditActions.CreateUser.Should().NotBeNullOrEmpty();
        AuditActions.UpdateUser.Should().NotBeNullOrEmpty();
        AuditActions.DeactivateUser.Should().NotBeNullOrEmpty();

        // Tenants
        AuditActions.CreateTenant.Should().NotBeNullOrEmpty();
        AuditActions.UpdateTenant.Should().NotBeNullOrEmpty();
        AuditActions.DeleteTenant.Should().NotBeNullOrEmpty();

        // Groups
        AuditActions.CreateGroup.Should().NotBeNullOrEmpty();
        AuditActions.UpdateGroup.Should().NotBeNullOrEmpty();
        AuditActions.DeleteGroup.Should().NotBeNullOrEmpty();

        // Roles
        AuditActions.CreateRole.Should().NotBeNullOrEmpty();
        AuditActions.UpdateRole.Should().NotBeNullOrEmpty();
        AuditActions.DeleteRole.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void SettingKeys_Has_AuditRetentionDays()
    {
        SettingKeys.AuditRetentionDays.Should().Be("Audit.RetentionDays");
    }
}
