using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace KopolArt.Mobile.Models
{
    public class BottomNavItemModel : INotifyPropertyChanged
    {
        private string _title = string.Empty;
        private string _iconGlyph = string.Empty;
        private bool _isSelected;
        private bool _hasBadge;

        public BottomNavTab Tab { get; init; }

        public string Title
        {
            get => _title;
            set => SetField(ref _title, value);
        }

        public string IconGlyph
        {
            get => _iconGlyph;
            set => SetField(ref _iconGlyph, value);
        }

        public bool IsSelected
        {
            get => _isSelected;
            set => SetField(ref _isSelected, value);
        }

        public bool HasBadge
        {
            get => _hasBadge;
            set => SetField(ref _hasBadge, value);
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
                return false;

            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
            return true;
        }
    }
}
