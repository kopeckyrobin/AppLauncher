using System.Windows.Input;
using Microsoft.Maui.Controls.Shapes;
using Path = Microsoft.Maui.Controls.Shapes.Path;

namespace AppLauncher.Views;

/// <summary>
/// Tlačítko s vektorovou ikonou (16×16, kreslenou tahem). Ikona je obyčejný MAUI <see cref="Path"/>,
/// takže vypadá stejně na Windows i na macOS — na rozdíl od glyphů ze Segoe MDL2 Assets,
/// které na macOS neexistují.
/// </summary>
public sealed class IconButton : ContentView
{
    public static readonly BindableProperty CommandProperty = BindableProperty.Create(
        nameof(Command), typeof(ICommand), typeof(IconButton));

    public static readonly BindableProperty IconProperty = BindableProperty.Create(
        nameof(Icon), typeof(Geometry), typeof(IconButton));

    public static readonly BindableProperty IconColorProperty = BindableProperty.Create(
        nameof(IconColor), typeof(Color), typeof(IconButton), Colors.Gray,
        propertyChanged: (bindable, _, value) => ((IconButton)bindable)._path.Stroke = new SolidColorBrush((Color)value));

    public static readonly BindableProperty ButtonStyleProperty = BindableProperty.Create(
        nameof(ButtonStyle), typeof(Style), typeof(IconButton),
        propertyChanged: (bindable, _, value) => ((IconButton)bindable)._button.Style = (Style?)value);

    public static readonly BindableProperty ToolTipProperty = BindableProperty.Create(
        nameof(ToolTip), typeof(string), typeof(IconButton),
        propertyChanged: (bindable, _, value) => ToolTipProperties.SetText(((IconButton)bindable)._button, value));

    private readonly Button _button;
    private readonly Path _path;

    public IconButton()
    {
        this._button = new Button { Padding = 0 };
        this._button.SetBinding(Button.CommandProperty, new Binding(nameof(this.Command), source: this));

        Path path = this._path = new()
        {
            Stroke = new SolidColorBrush(Colors.Gray),
            InputTransparent = true,
            WidthRequest = 16,
            HeightRequest = 16,
            Aspect = Stretch.None,
            StrokeThickness = 1.3,
            StrokeLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center
        };

        path.SetBinding(Path.DataProperty, new Binding(nameof(this.Icon), source: this));

        this.Content = new Grid { Children = { this._button, path } };
    }

    public ICommand? Command
    {
        get { return (ICommand?)this.GetValue(CommandProperty); }
        set { this.SetValue(CommandProperty, value); }
    }

    public Geometry? Icon
    {
        get { return (Geometry?)this.GetValue(IconProperty); }
        set { this.SetValue(IconProperty, value); }
    }

    public Color IconColor
    {
        get { return (Color)this.GetValue(IconColorProperty); }
        set { this.SetValue(IconColorProperty, value); }
    }

    public Style? ButtonStyle
    {
        get { return (Style?)this.GetValue(ButtonStyleProperty); }
        set { this.SetValue(ButtonStyleProperty, value); }
    }

    public string? ToolTip
    {
        get { return (string?)this.GetValue(ToolTipProperty); }
        set { this.SetValue(ToolTipProperty, value); }
    }
}
