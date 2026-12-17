using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using KopolArt.Mobile.Helpers;
using KopolArt.Mobile.Presentation;

namespace KopolArt.Mobile.Models
{
    public interface IDateGroup<in T>
    {
        int Count { get; }
        bool Contains(T item);
        bool Remove(T item);
    }

    public abstract class DateGroupBase<T> : ObservableCollection<T>, IDateGroup<T>
    {
        public string GroupTitle { get; set; } = string.Empty;
        public string GroupIcon { get; set; } = string.Empty;
        public int ItemCount => Count;
        public virtual string CountBadgeText => $"{Count.ToPersianDigits()} مورد";

        protected DateGroupBase(string groupTitle, string groupIcon, IEnumerable<T> items) : base(items)
        {
            GroupTitle = groupTitle;
            GroupIcon = groupIcon;
        }

        protected override void OnCollectionChanged(NotifyCollectionChangedEventArgs e)
        {
            base.OnCollectionChanged(e);
            OnPropertyChanged(new PropertyChangedEventArgs(nameof(ItemCount)));
            OnPropertyChanged(new PropertyChangedEventArgs(nameof(CountBadgeText)));
        }
    }

    public class HistoryDateGroup(string groupTitle, string groupIcon, IEnumerable<HistoryDisplayItem> items)
        : DateGroupBase<HistoryDisplayItem>(groupTitle, groupIcon, items)
    {
        public override string CountBadgeText => $"{Count.ToPersianDigits()} صفحه";
    }

    public class BookmarkDateGroup(string groupTitle, string groupIcon, IEnumerable<BookmarkDisplayItem> items)
        : DateGroupBase<BookmarkDisplayItem>(groupTitle, groupIcon, items)
    {
        public override string CountBadgeText => $"{Count.ToPersianDigits()} نشان";
    }

    public class DownloadDateGroup(string groupTitle, string groupIcon, IEnumerable<DownloadDisplayItem> items)
        : DateGroupBase<DownloadDisplayItem>(groupTitle, groupIcon, items)
    {
        public override string CountBadgeText => $"{Count.ToPersianDigits()} فایل";
    }
}
