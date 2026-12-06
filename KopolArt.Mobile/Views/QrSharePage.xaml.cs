using KopolArt.Mobile.Helpers;
using KopolArt.Mobile.ViewModels;

namespace KopolArt.Mobile.Views
{
    public partial class QrSharePage : ContentPage
    {
        public QrSharePage(QrShareViewModel viewModel)
        {
            InitializeComponent();
            BindingContext = viewModel;
            LandscapeSafeAreaHelper.Attach(this);
        }
    }
}
