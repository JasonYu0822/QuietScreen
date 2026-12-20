using System;
using System.Windows.Media;

namespace QuietScreen
{
    internal sealed class MediaSnapshot
    {
        internal bool Available;
        internal string Title;
        internal string Artist;
        internal string Album;
        internal string SourceAppId;
        internal string SourceName;
        internal bool IsPlaying;
        internal ImageSource Artwork;

        internal static MediaSnapshot Unavailable()
        {
            return new MediaSnapshot
            {
                Available = false,
                Title = String.Empty,
                Artist = String.Empty,
                Album = String.Empty,
                SourceAppId = String.Empty,
                SourceName = String.Empty,
                IsPlaying = false
            };
        }

        internal MediaSnapshot Clone()
        {
            return new MediaSnapshot
            {
                Available = Available,
                Title = Title ?? String.Empty,
                Artist = Artist ?? String.Empty,
                Album = Album ?? String.Empty,
                SourceAppId = SourceAppId ?? String.Empty,
                SourceName = SourceName ?? String.Empty,
                IsPlaying = IsPlaying,
                Artwork = Artwork
            };
        }

        internal bool SameContent(MediaSnapshot other)
        {
            if (other == null)
            {
                return false;
            }

            return Available == other.Available &&
                IsPlaying == other.IsPlaying &&
                String.Equals(
                    Title ?? String.Empty,
                    other.Title ?? String.Empty,
                    StringComparison.Ordinal) &&
                String.Equals(
                    Artist ?? String.Empty,
                    other.Artist ?? String.Empty,
                    StringComparison.Ordinal) &&
                String.Equals(
                    SourceName ?? String.Empty,
                    other.SourceName ?? String.Empty,
                    StringComparison.Ordinal) &&
                Object.ReferenceEquals(Artwork, other.Artwork);
        }

        internal string DisplayTitle
        {
            get
            {
                if (!String.IsNullOrWhiteSpace(Title))
                {
                    return Title.Trim();
                }

                if (!String.IsNullOrWhiteSpace(SourceName))
                {
                    return SourceName.Trim();
                }

                return "正在播放";
            }
        }
    }
}
