using KopolArt.Mobile.Helpers;
using KopolArt.Mobile.ViewModels;

namespace KopolArt.Mobile.Views;

public partial class WallpaperPlaylistPage : ContentPage
{
    private readonly WallpaperPlaylistViewModel _viewModel;

    public WallpaperPlaylistPage(WallpaperPlaylistViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
        LandscapeSafeAreaHelper.Attach(this);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }
}
