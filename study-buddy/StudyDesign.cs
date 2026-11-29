using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

internal static class StudyDesign
{
    internal static Brush Color(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    internal static readonly Brush Ink = Color("#171D20");
    internal static readonly Brush Surface = Color("#222B2E");
    internal static readonly Brush Outline = Color("#49595D");
    internal static readonly Brush Paper = Color("#F7F6ED");
    internal static readonly Brush Muted = Color("#B6C4C5");
    internal static readonly Brush Gold = Color("#FFD664");

    internal static TextBlock Text(string value, double size, Brush color, bool bold = false)
    {
        return new TextBlock
        {
            Text = value, FontSize = size, FontFamily = new FontFamily("Segoe UI"),
            Foreground = color, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal
        };
    }

    internal static Button Button(string label, bool primary)
    {
        var button = new Button
        {
            Content = label, Padding = new Thickness(12, 6, 12, 6), MinHeight = 34,
            FontFamily = new FontFamily("Segoe UI"), FontWeight = FontWeights.SemiBold,
            FontSize = 12, Foreground = primary ? Ink : Paper,
            Background = primary ? Gold : Surface, BorderBrush = primary ? Gold : Outline,
            BorderThickness = new Thickness(1)
        };
        var template = new ControlTemplate(typeof(Button));
        var border = new FrameworkElementFactory(typeof(Border));
        border.Name = "Frame";
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(presenter);
        template.VisualTree = border;
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, Color(primary ? "#FFE395" : "#324347"), "Frame"));
        var focus = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
        focus.Setters.Add(new Setter(Border.BorderBrushProperty, Paper, "Frame"));
        template.Triggers.Add(hover);
        template.Triggers.Add(focus);
        button.Template = template;
        return button;
    }
}
