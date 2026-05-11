namespace VPCP.Core.Interfaces;

public interface IPermissionService
{
    Task<bool> HasPermissionAsync(int userId, string permissionCode);
    Task<IList<string>> GetUserPermissionsAsync(int userId);
}
