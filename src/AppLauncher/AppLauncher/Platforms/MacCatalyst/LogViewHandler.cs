using Foundation;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;
using UIKit;

namespace AppLauncher.Views;

public sealed class LogViewHandler : ViewHandler<LogView, UITextView>
{
    private const int MaximumHighlights = 1000;
    private const double FollowEndThreshold = 8;

    private static readonly UIColor HighlightBackground = UIColor.FromRGB(217, 164, 65);
    private static readonly UIColor HighlightForeground = UIColor.FromRGB(20, 23, 28);

    public static readonly IPropertyMapper<LogView, LogViewHandler> Mapper = new PropertyMapper<LogView, LogViewHandler>(ViewHandler.ViewMapper)
    {
        [nameof(LogView.TextColor)] = MapStyle,
        [nameof(LogView.FontFamily)] = MapStyle,
        [nameof(LogView.FontSize)] = MapStyle,
        [nameof(LogView.Content)] = MapContent
    };

    private string _text = String.Empty;
    private string _search = String.Empty;
    private LogContent? _pending;
    private UIFont _font = UIFont.GetMonospacedSystemFont(12, UIFontWeight.Regular)!;
    private UIColor _textColor = UIColor.Gray;

    public LogViewHandler()
        : base(Mapper)
    {
    }

    protected override UITextView CreatePlatformView()
    {
        UITextView textView = new()
        {
            Editable = false,
            Selectable = true,
            BackgroundColor = UIColor.Clear,
            TextContainerInset = new UIEdgeInsets(4, 4, 4, 4),
            ShowsVerticalScrollIndicator = true,
            AlwaysBounceVertical = false,
            DataDetectorTypes = UIDataDetectorType.None
        };

        textView.TextContainer.LineFragmentPadding = 0;
        return textView;
    }

    protected override void ConnectHandler(UITextView platformView)
    {
        base.ConnectHandler(platformView);
        platformView.SelectionChanged += this.OnSelectionChanged;
    }

    protected override void DisconnectHandler(UITextView platformView)
    {
        platformView.SelectionChanged -= this.OnSelectionChanged;
        base.DisconnectHandler(platformView);
    }

    private static void MapStyle(LogViewHandler handler, LogView view)
    {
        handler._textColor = view.TextColor.ToPlatform();

        nfloat size = (nfloat)view.FontSize;
        UIFont? font = String.IsNullOrEmpty(view.FontFamily) ? null : UIFont.FromName(view.FontFamily, size);
        handler._font = font ?? UIFont.GetMonospacedSystemFont(size, UIFontWeight.Regular)!;

        handler.Render(handler._text, handler._search, scrollToMatch: false);
    }

    private static void MapContent(LogViewHandler handler, LogView view)
    {
        handler.UpdateContent(view.Content ?? LogContent.Empty);
    }

    private void UpdateContent(LogContent content)
    {
        string text = content.Text;
        string search = content.SearchText ?? String.Empty;

        bool textChanged = !String.Equals(text, this._text, StringComparison.Ordinal);
        bool searchChanged = !String.Equals(search, this._search, StringComparison.Ordinal);

        if (!textChanged && !searchChanged)
        {
            this._pending = null;
            return;
        }

        UITextView textView = this.PlatformView;

        // Prázdný obsah posílá MainPage při přepnutí projektu: vždy ho použít a zrušit výběr,
        // jinak by na macOS (kde výběr zůstává i po kliknutí jinam) zůstal viset starý log.
        if (text.Length == 0 && search.Length == 0)
        {
            this._pending = null;
            textView.SelectedRange = new NSRange(0, 0);
            this.Render(text, search, scrollToMatch: false);
            return;
        }

        // Nepřepisovat text pod rukama, když si uživatel v logu právě něco označuje ke zkopírování.
        if (!searchChanged && this._text.Length > 0 && textView.IsFirstResponder && textView.SelectedRange.Length > 0)
        {
            this._pending = content;
            return;
        }

        this._pending = null;
        this.Render(text, search, searchChanged);
    }

    private void OnSelectionChanged(object? sender, EventArgs eventArgs)
    {
        LogContent? pending = this._pending;

        if (pending is null || this.PlatformView.SelectedRange.Length > 0)
        {
            return;
        }

        this._pending = null;
        this.Render(pending.Text, pending.SearchText ?? String.Empty, scrollToMatch: false);
    }

    private void Render(string text, string search, bool scrollToMatch)
    {
        UITextView textView = this.PlatformView;
        if (textView is null)
        {
            return;
        }

        bool wasEmpty = this._text.Length == 0;
        double maxOffset = Math.Max(textView.ContentSize.Height - textView.Bounds.Height + textView.ContentInset.Bottom, 0);
        bool followEnd = wasEmpty || maxOffset - textView.ContentOffset.Y < FollowEndThreshold;
        CoreGraphics.CGPoint offset = textView.ContentOffset;

        this._text = text;
        this._search = search;

        NSMutableAttributedString attributed = new(text, new UIStringAttributes
        {
            Font = this._font,
            ForegroundColor = this._textColor
        });

        int firstMatch = search.Length > 0 ? Highlight(attributed, text, search) : -1;

        textView.AttributedText = attributed;
        textView.LayoutIfNeeded();

        if (scrollToMatch && firstMatch >= 0)
        {
            textView.ScrollRangeToVisible(new NSRange(firstMatch, search.Length));
            return;
        }

        if (followEnd)
        {
            if (text.Length > 0)
            {
                textView.ScrollRangeToVisible(new NSRange(text.Length - 1, 1));
            }

            return;
        }

        textView.SetContentOffset(offset, animated: false);
    }

    private static int Highlight(NSMutableAttributedString attributed, string text, string search)
    {
        UIStringAttributes highlight = new()
        {
            BackgroundColor = HighlightBackground,
            ForegroundColor = HighlightForeground
        };

        int first = -1;
        int count = 0;
        int index = 0;

        while (count < MaximumHighlights)
        {
            index = text.IndexOf(search, index, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                break;
            }

            attributed.AddAttributes(highlight, new NSRange(index, search.Length));

            if (first < 0)
            {
                first = index;
            }

            index += search.Length;
            count++;
        }

        return first;
    }
}
