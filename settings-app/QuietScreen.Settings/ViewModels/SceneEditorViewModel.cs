using System;
using QuietScreen;

namespace QuietScreenSettings.ViewModels
{
    public sealed class SceneEditorViewModel : ObservableObject
    {
        private readonly SceneDefinition _draft;

        internal SceneEditorViewModel(
            SceneDefinition scene,
            bool isNew)
        {
            if (scene == null)
            {
                throw new ArgumentNullException("scene");
            }

            _draft = scene.Clone();
            IsNew = isNew;

            if (String.Equals(
                _draft.Type,
                SceneTypes.FlipClock,
                StringComparison.Ordinal))
            {
                if (_draft.FlipClock == null)
                {
                    _draft.FlipClock = FlipClockScene.CreateDefault();
                }
            }
            else if (String.Equals(
                _draft.Type,
                SceneTypes.Text,
                StringComparison.Ordinal))
            {
                if (_draft.Text == null)
                {
                    _draft.Text = TextScene.CreateDefault();
                }
            }
        }

        public bool IsNew { get; private set; }

        public string EditorTitle
        {
            get { return IsNew ? "新建场景" : "编辑场景"; }
        }

        public string TypeLabel
        {
            get { return SceneDisplayText.GetTypeLabel(_draft); }
        }

        public bool IsFlipClock
        {
            get
            {
                return String.Equals(
                    _draft.Type,
                    SceneTypes.FlipClock,
                    StringComparison.Ordinal);
            }
        }

        public bool IsText
        {
            get
            {
                return String.Equals(
                    _draft.Type,
                    SceneTypes.Text,
                    StringComparison.Ordinal);
            }
        }

        public SceneDefinition PreviewScene
        {
            get { return _draft.Clone(); }
        }

        public string Name
        {
            get { return _draft.Name ?? String.Empty; }
            set
            {
                value = value ?? String.Empty;
                if (String.Equals(_draft.Name, value, StringComparison.Ordinal))
                {
                    return;
                }

                _draft.Name = value;
                OnPropertyChanged();
                TouchPreview();
            }
        }

        public bool AnimateFlips
        {
            get
            {
                return _draft.FlipClock != null &&
                    _draft.FlipClock.AnimateFlips;
            }
            set
            {
                EnsureFlipClock();
                if (_draft.FlipClock.AnimateFlips == value)
                {
                    return;
                }

                _draft.FlipClock.AnimateFlips = value;
                OnPropertyChanged();
                TouchPreview();
            }
        }

        public bool ShowMedia
        {
            get
            {
                return _draft.FlipClock != null &&
                    _draft.FlipClock.ShowMedia;
            }
            set
            {
                EnsureFlipClock();
                if (_draft.FlipClock.ShowMedia == value)
                {
                    return;
                }

                _draft.FlipClock.ShowMedia = value;
                OnPropertyChanged();
                TouchPreview();
            }
        }

        public bool DimAtNight
        {
            get
            {
                return _draft.FlipClock != null &&
                    _draft.FlipClock.DimAtNight;
            }
            set
            {
                EnsureFlipClock();
                if (_draft.FlipClock.DimAtNight == value)
                {
                    return;
                }

                _draft.FlipClock.DimAtNight = value;
                OnPropertyChanged();
                TouchPreview();
            }
        }

        public string Emoji
        {
            get { return _draft.Text == null ? String.Empty : _draft.Text.Emoji; }
            set
            {
                EnsureText();
                value = value ?? String.Empty;
                if (String.Equals(_draft.Text.Emoji, value, StringComparison.Ordinal))
                {
                    return;
                }

                _draft.Text.Emoji = value;
                OnPropertyChanged();
                TouchPreview();
            }
        }

        public string Title
        {
            get { return _draft.Text == null ? String.Empty : _draft.Text.Title; }
            set
            {
                EnsureText();
                value = value ?? String.Empty;
                if (String.Equals(_draft.Text.Title, value, StringComparison.Ordinal))
                {
                    return;
                }

                _draft.Text.Title = value;
                OnPropertyChanged();
                TouchPreview();
            }
        }

        public string Description
        {
            get
            {
                return _draft.Text == null
                    ? String.Empty
                    : _draft.Text.Description;
            }
            set
            {
                EnsureText();
                value = value ?? String.Empty;
                if (String.Equals(
                    _draft.Text.Description,
                    value,
                    StringComparison.Ordinal))
                {
                    return;
                }

                _draft.Text.Description = value;
                OnPropertyChanged();
                TouchPreview();
            }
        }

        public double EmojiScalePercent
        {
            get
            {
                return _draft.Text == null
                    ? 100
                    : Math.Round(_draft.Text.EmojiScale * 100);
            }
            set
            {
                EnsureText();
                double normalized = NormalizePercent(value);
                double scale = normalized / 100.0;
                if (Math.Abs(_draft.Text.EmojiScale - scale) < 0.000001)
                {
                    return;
                }

                _draft.Text.EmojiScale = scale;
                OnPropertyChanged();
                TouchPreview();
            }
        }

        public double TitleScalePercent
        {
            get
            {
                return _draft.Text == null
                    ? 100
                    : Math.Round(_draft.Text.TitleScale * 100);
            }
            set
            {
                EnsureText();
                double normalized = NormalizePercent(value);
                double scale = normalized / 100.0;
                if (Math.Abs(_draft.Text.TitleScale - scale) < 0.000001)
                {
                    return;
                }

                _draft.Text.TitleScale = scale;
                OnPropertyChanged();
                TouchPreview();
            }
        }

        public double DescriptionScalePercent
        {
            get
            {
                return _draft.Text == null
                    ? 100
                    : Math.Round(_draft.Text.DescriptionScale * 100);
            }
            set
            {
                EnsureText();
                double normalized = NormalizePercent(value);
                double scale = normalized / 100.0;
                if (Math.Abs(_draft.Text.DescriptionScale - scale) < 0.000001)
                {
                    return;
                }

                _draft.Text.DescriptionScale = scale;
                OnPropertyChanged();
                TouchPreview();
            }
        }

        internal bool TryCreateForSave(
            out SceneDefinition scene,
            out string errorMessage)
        {
            scene = null;
            errorMessage = null;

            SceneDefinition candidate = _draft.Clone();
            string name = SceneText.NormalizeSingleLine(
                candidate.Name,
                SceneText.MaximumNameLength);
            if (String.IsNullOrEmpty(name))
            {
                errorMessage = "场景名称不能为空。";
                return false;
            }

            if (!SceneLibrary.IsKnownType(candidate.Type))
            {
                errorMessage = "不支持的场景类型。";
                return false;
            }

            candidate.Name = name;
            candidate.Normalize();
            scene = candidate;
            return true;
        }

        private void TouchPreview()
        {
            OnPropertyChanged("PreviewScene");
        }

        private void EnsureFlipClock()
        {
            if (_draft.FlipClock == null)
            {
                _draft.FlipClock = FlipClockScene.CreateDefault();
            }
        }

        private void EnsureText()
        {
            if (_draft.Text == null)
            {
                _draft.Text = TextScene.CreateDefault();
            }
        }

        private static double NormalizePercent(double value)
        {
            if (Double.IsNaN(value) || Double.IsInfinity(value))
            {
                return 100;
            }

            return Math.Min(Math.Max(Math.Round(value), 65), 175);
        }
    }
}
