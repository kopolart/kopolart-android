using KopolArt.Mobile.Models;
using KopolArt.Mobile.ViewModels;

namespace KopolArt.Mobile.Views
{
    public partial class BottomNavBarView : ContentView
    {
        public static readonly BindableProperty ActiveTabProperty = BindableProperty.Create(
            nameof(ActiveTab),
            typeof(BottomNavTab),
            typeof(BottomNavBarView),
            BottomNavTab.None,
            propertyChanged: OnActiveTabChanged);

        private readonly BottomNavBarViewModel? _viewModel;

        public BottomNavTab ActiveTab
        {
            get => (BottomNavTab)GetValue(ActiveTabProperty);
            set => SetValue(ActiveTabProperty, value);
        }

        public BottomNavBarView()
        {
            InitializeComponent();

            var services = IPlatformApplication.Current?.Services
                           ?? Application.Current?.Handler?.MauiContext?.Services;
            _viewModel = services?.GetService<BottomNavBarViewModel>();

            if (_viewModel != null)
            {
                RootBorder.BindingContext = _viewModel;
                _viewModel.SetActiveTab(ActiveTab);
            }

            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

        public void Refresh()
        {
            if (_viewModel == null)
                return;

            _viewModel.SetActiveTab(ActiveTab);
            _viewModel.RefreshState();
        }

        private static void OnActiveTabChanged(BindableObject bindable, object oldValue, object newValue)
        {
            if (bindable is BottomNavBarView view && newValue is BottomNavTab tab)
            {
                view._viewModel?.SetActiveTab(tab);
            }
        }

        private void OnLoaded(object? sender, EventArgs e)
        {
            if (_viewModel == null)
                return;

            _viewModel.SetActiveTab(ActiveTab);
            _viewModel.Attach();
        }

        private void OnUnloaded(object? sender, EventArgs e)
        {
            _viewModel?.Detach();
        }
    }
}
