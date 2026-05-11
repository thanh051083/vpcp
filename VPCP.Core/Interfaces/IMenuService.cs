using VPCP.Core.Models;

namespace VPCP.Core.Interfaces;

public interface IMenuService
{
    Task<IList<MenuItemViewModel>> GetOrderedItemsAsync();
    Task<IList<MenuItemViewModel>> GetAllItemsForAdminAsync();
    Task EnsureDefaultsSeededAsync(string user);
    IList<MenuItemViewModel> GetDefaultItems();
    void InvalidateCache();
}
