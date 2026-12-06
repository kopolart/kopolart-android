using System.ComponentModel;
using System.Runtime.CompilerServices;
using KopolArt.Mobile.Models;

namespace KopolArt.Mobile.Presentation
{
    public class WallpaperPlaylistDisplayItem : INotifyPropertyChanged
    {
        private ImageSource? _thumbnailSource;

        public WallpaperPlaylistEntry Entry { get; }
        public string Id => Entry.Id;
        public string FileName => Entry.FileName;
        public string LocalFilePath => Entry.LocalFilePath;

        public ImageSource? ThumbnailSource
        {
            get => _thumbnailSource;
            set
            {
                if (ReferenceEquals(_thumbnailSource, value))
                    return;

                _thumbnailSource = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasThumbnail));
                OnPropertyChanged(nameof(ShowPlaceholder));
            }
        }

        public bool HasThumbnail => _thumbnailSource != null;
        public bool ShowPlaceholder => _thumbnailSource == null;

        public WallpaperPlaylistDisplayItem(WallpaperPlaylistEntry entry)
        {
            Entry = entry;
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
