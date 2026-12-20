using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using QuietScreen;

namespace QuietScreenSettings.Services
{
    internal static class DialogHelper
    {
        internal static async Task ShowErrorAsync(
            XamlRoot xamlRoot,
            string title,
            string message)
        {
            ContentDialog dialog = new ContentDialog
            {
                XamlRoot = xamlRoot,
                Title = title,
                Content = new TextBlock
                {
                    Text = String.IsNullOrWhiteSpace(message)
                        ? "发生了未知错误。"
                        : message,
                    TextWrapping = TextWrapping.Wrap
                },
                CloseButtonText = "关闭",
                DefaultButton = ContentDialogButton.Close
            };
            PrepareDialog(dialog);
            await dialog.ShowAsync();
        }

        internal static async Task<bool> ConfirmDeleteAsync(
            XamlRoot xamlRoot,
            string sceneName,
            bool isUnknown)
        {
            string message = "确定删除「" + sceneName + "」吗？\n\n" +
                "删除后不可撤销。";
            if (isUnknown)
            {
                message +=
                    "\n\n其他场景和未识别字段会保持原样。";
            }

            ContentDialog dialog = new ContentDialog
            {
                XamlRoot = xamlRoot,
                Title = "删除场景",
                Content = new TextBlock
                {
                    Text = message,
                    TextWrapping = TextWrapping.Wrap
                },
                PrimaryButtonText = "删除",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Close
            };
            PrepareDialog(dialog);
            ContentDialogResult result = await dialog.ShowAsync();
            return result == ContentDialogResult.Primary;
        }

        internal static async Task<NewSceneRequest> ShowNewSceneAsync(
            XamlRoot xamlRoot)
        {
            TextBox nameBox = new TextBox
            {
                Header = "场景名称",
                MaxLength = SceneText.MaximumNameLength,
                Text = "新场景",
                Width = 360
            };
            ComboBox typeBox = new ComboBox
            {
                Header = "场景类型",
                SelectedIndex = 0,
                Width = 360
            };
            ComboBoxItem flipItem = new ComboBoxItem
            {
                Content = "翻页时钟"
            };
            flipItem.Tag = SceneTypes.FlipClock;
            ComboBoxItem textItem = new ComboBoxItem
            {
                Content = "文字留言"
            };
            textItem.Tag = SceneTypes.Text;
            typeBox.Items.Add(flipItem);
            typeBox.Items.Add(textItem);

            StackPanel content = new StackPanel
            {
                Spacing = 12
            };
            content.Children.Add(nameBox);
            content.Children.Add(typeBox);

            ContentDialog dialog = new ContentDialog
            {
                XamlRoot = xamlRoot,
                Title = "新建场景",
                Content = content,
                PrimaryButtonText = "继续",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Primary
            };
            PrepareDialog(dialog);

            bool valid = false;
            dialog.PrimaryButtonClick += delegate(
                ContentDialog sender,
                ContentDialogButtonClickEventArgs args)
            {
                string name = (nameBox.Text ?? String.Empty).Trim();
                if (String.IsNullOrWhiteSpace(name))
                {
                    nameBox.Header = "请输入场景名称";
                    args.Cancel = true;
                    return;
                }

                nameBox.Header = "场景名称";
                valid = true;
            };

            ContentDialogResult result = await dialog.ShowAsync();
            if (result != ContentDialogResult.Primary || !valid)
            {
                return null;
            }

            ComboBoxItem selected = typeBox.SelectedItem as ComboBoxItem;
            string type = selected == null
                ? SceneTypes.FlipClock
                : selected.Tag as string;
            if (!SceneLibrary.IsKnownType(type))
            {
                type = SceneTypes.FlipClock;
            }

            return new NewSceneRequest(
                type,
                (nameBox.Text ?? String.Empty).Trim());
        }

        private static void PrepareDialog(ContentDialog dialog)
        {
            App app = Application.Current as App;
            if (app == null || app.Services == null ||
                app.Services.Theme == null)
            {
                return;
            }

            app.Services.Theme.PrepareDialog(dialog);
        }
    }
}
