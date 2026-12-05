using Foundation;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;
using UIKit;

namespace AppLauncher.Views;

/// <summary>
/// Výchozí MAUI Picker na Mac Catalyst zobrazuje UIPickerView v alertu, což Mac idiom
/// (UIDeviceFamily 6) nepodporuje a UIKit při otevření vyhodí výjimku. Tady je Picker
/// vykreslený jako tlačítko s nativním pop-up menu.
/// </summary>
public sealed class MacPickerHandler : ViewHandler<IPicker, UIButton>
{
    public static readonly IPropertyMapper<IPicker, MacPickerHandler> Mapper = new PropertyMapper<IPicker, MacPickerHandler>(ViewHandler.ViewMapper)
    {
        [nameof(IPicker.Items)] = MapContent,
        [nameof(IPicker.SelectedIndex)] = MapContent,
        [nameof(IPicker.Title)] = MapContent,
        [nameof(IPicker.TitleColor)] = MapContent,
        [nameof(ITextStyle.TextColor)] = MapContent,
        [nameof(ITextStyle.Font)] = MapContent
    };

    public MacPickerHandler()
        : base(Mapper)
    {
    }

    protected override UIButton CreatePlatformView()
    {
        UIButton button = new(UIButtonType.Custom)
        {
            // V Mac idiomu se tlačítko jinak kreslí jako AppKit control, který ignoruje
            // UIButtonConfiguration (titulek i šipka by zůstaly prázdné).
            PreferredBehavioralStyle = UIBehavioralStyle.Pad,
            ShowsMenuAsPrimaryAction = true,
            HorizontalAlignment = UIControlContentHorizontalAlignment.Fill,
            ClipsToBounds = true
        };

        button.Layer.CornerRadius = 4;
        return button;
    }

    private static void MapContent(MacPickerHandler handler, IPicker picker)
    {
        handler.UpdateContent();
    }

    private void UpdateContent()
    {
        IPicker? picker = this.VirtualView;
        UIButton? button = this.PlatformView;

        if (picker is null || button is null)
        {
            return;
        }

        int count = picker.GetCount();
        int selected = picker.SelectedIndex;
        bool hasSelection = selected >= 0 && selected < count;

        string text = hasSelection ? picker.GetItem(selected) : picker.Title ?? String.Empty;
        UIColor foreground = hasSelection
            ? picker.TextColor?.ToPlatform() ?? UIColor.Label
            : picker.TitleColor?.ToPlatform() ?? UIColor.SecondaryLabel;

        UIFont font = this.ResolveFont(picker);

        UIButtonConfiguration configuration = UIButtonConfiguration.PlainButtonConfiguration;
        configuration.ContentInsets = new NSDirectionalEdgeInsets(0, 10, 0, 8);
        configuration.TitleLineBreakMode = UILineBreakMode.TailTruncation;
        configuration.AttributedTitle = new NSAttributedString(text, new UIStringAttributes
        {
            Font = font,
            ForegroundColor = foreground
        });
        configuration.Image = UIImage.GetSystemImage("chevron.up.chevron.down");
        configuration.PreferredSymbolConfigurationForImage = UIImageSymbolConfiguration.Create(UIFont.SystemFontOfSize(9)!);
        configuration.ImagePlacement = NSDirectionalRectEdge.Trailing;
        configuration.ImagePadding = 6;
        configuration.BaseForegroundColor = UIColor.SecondaryLabel;

        button.Configuration = configuration;
        button.HorizontalAlignment = UIControlContentHorizontalAlignment.Fill;
        button.Menu = this.BuildMenu(picker, count, selected);
    }

    private UIFont ResolveFont(IPicker picker)
    {
        IFontManager? fontManager = this.MauiContext?.Services.GetService<IFontManager>();
        return fontManager?.GetFont(picker.Font) ?? UIFont.SystemFontOfSize(12)!;
    }

    private UIMenu BuildMenu(IPicker picker, int count, int selected)
    {
        UIMenuElement[] actions = new UIMenuElement[count];

        for (int index = 0; index < count; index++)
        {
            int captured = index;
            UIAction action = UIAction.Create(picker.GetItem(index), null, null, _ => this.Select(captured));
            action.State = index == selected ? UIMenuElementState.On : UIMenuElementState.Off;
            actions[index] = action;
        }

        return UIMenu.Create(String.Empty, null, UIMenuIdentifier.None, UIMenuOptions.SingleSelection, actions);
    }

    private void Select(int index)
    {
        IPicker? picker = this.VirtualView;
        if (picker is null || index == picker.SelectedIndex)
        {
            return;
        }

        picker.SelectedIndex = index;
        this.UpdateContent();
    }
}
