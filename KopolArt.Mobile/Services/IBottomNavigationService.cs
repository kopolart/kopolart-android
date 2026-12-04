using KopolArt.Mobile.Models;

namespace KopolArt.Mobile.Services
{
    public interface IBottomNavigationService
    {
        Task NavigateToTabAsync(BottomNavTab targetTab, BottomNavTab currentTab);
        Task NavigateToBrowserAsync(string? explicitUrl = null);
    }
}
