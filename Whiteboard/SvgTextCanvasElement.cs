using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Xml.Linq;

namespace ClassAgent.Whiteboard
{
    /// <summary>
    /// A selectable canvas element whose content is represented as SVG text and rendered
    /// as vector glyph geometry. It never creates WPF Ink Stroke objects.
    /// </summary>
    internal sealed class SvgTextCanvasElement : FrameworkElement
    {
        private sealed class TextLine
        {
            public string Text { get; set; }
            public FormattedText Formatted { get; set; }
            public double Top { get; set; }
        }

        private readonly List<TextLine> _lines = new List<TextLine>();
        private readonly Brush _brush;
        private readonly Typeface _typeface;
        private readonly double _fontSize;
        private readonly double _padding = 12;
        private readonly double _lineHeight;

        public string SvgMarkup { get; }
        public string PlainText { get; }

        public SvgTextCanvasElement(string text, double maxWidth, double fontSize,
            string color, string fontFamily)
        {
            PlainText = text ?? "";
            _fontSize = Math.Max(12, Math.Min(96, fontSize));
            var familyName = string.IsNullOrWhiteSpace(fontFamily) ? "SimSun" : fontFamily.Trim();
            var family = new FontFamily(familyName);
            _typeface = new Typeface(family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            _brush = new SolidColorBrush(ParseColor(color));
            _brush.Freeze();

            var contentWidth = Math.Max(120, maxWidth - _padding * 2);
            var lines = WrapText(PlainText, contentWidth);
            var y = _padding;
            var measuredLineHeight = _fontSize * 1.45;
            foreach (var line in lines)
            {
                var formatted = CreateFormattedText(line);
                _lineHeight = 0; // assigned below after all metrics are known
                _lines.Add(new TextLine { Text = line, Formatted = formatted, Top = y });
                y += Math.Max(measuredLineHeight, formatted.Height + _fontSize * 0.2);
            }

            _lineHeight = Math.Max(measuredLineHeight, _fontSize * 1.2);
            // Recompute stable baselines using a consistent line-height.
            y = _padding;
            foreach (var line in _lines)
            {
                line.Top = y;
                y += _lineHeight;
            }

            Width = Math.Max(120, maxWidth);
            Height = Math.Max(_fontSize + _padding * 2, y - _lineHeight + _fontSize + _padding);
            MinWidth = 120;
            MinHeight = _fontSize + _padding * 2;
            IsHitTestVisible = true;
            ClipToBounds = true;
            SvgMarkup = BuildSvg();
            Tag = SvgMarkup;
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            base.OnRender(drawingContext);
            drawingContext.DrawRectangle(Brushes.Transparent, null,
                new Rect(0, 0, ActualWidth > 0 ? ActualWidth : Width,
                    ActualHeight > 0 ? ActualHeight : Height));

            foreach (var line in _lines)
            {
                var geometry = line.Formatted.BuildGeometry(new Point(_padding, line.Top));
                drawingContext.DrawGeometry(_brush, null, geometry);
            }
        }

        private List<string> WrapText(string text, double maxWidth)
        {
            var result = new List<string>();
            var paragraphs = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            foreach (var paragraph in paragraphs)
            {
                if (paragraph.Length == 0)
                {
                    result.Add("");
                    continue;
                }

                var current = new StringBuilder();
                var enumerator = StringInfo.GetTextElementEnumerator(paragraph);
                while (enumerator.MoveNext())
                {
                    var element = enumerator.GetTextElement();
                    var candidate = current.ToString() + element;
                    if (current.Length > 0 && CreateFormattedText(candidate).WidthIncludingTrailingWhitespace > maxWidth)
                    {
                        result.Add(current.ToString());
                        current.Clear();
                    }
                    current.Append(element);
                }
                result.Add(current.ToString());
            }
            return result;
        }

        private FormattedText CreateFormattedText(string value)
            => new FormattedText(value ?? "", CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight, _typeface, _fontSize, _brush,
                VisualTreeHelper.GetDpi(this).PixelsPerDip);

        private string BuildSvg()
        {
            XNamespace svg = "http://www.w3.org/2000/svg";
            var root = new XElement(svg + "svg",
                new XAttribute("width", Width.ToString("0.##", CultureInfo.InvariantCulture)),
                new XAttribute("height", Height.ToString("0.##", CultureInfo.InvariantCulture)),
                new XAttribute("viewBox", $"0 0 {Width.ToString("0.##", CultureInfo.InvariantCulture)} {Height.ToString("0.##", CultureInfo.InvariantCulture)}"),
                new XElement(svg + "text",
                    new XAttribute("font-family", _typeface.FontFamily.Source),
                    new XAttribute("font-size", _fontSize.ToString("0.##", CultureInfo.InvariantCulture)),
                    new XAttribute("font-weight", "400"),
                    new XAttribute("fill", _brush.ToString()),
                    _lines.ConvertAll(line => new XElement(svg + "tspan",
                        new XAttribute("x", _padding.ToString("0.##", CultureInfo.InvariantCulture)),
                        new XAttribute("y", (line.Top + _fontSize).ToString("0.##", CultureInfo.InvariantCulture)),
                        line.Text))));
            return new XDocument(new XDeclaration("1.0", "utf-8", null), root)
                .ToString(SaveOptions.DisableFormatting);
        }

        private static Color ParseColor(string value)
        {
            try
            {
                return (Color)ColorConverter.ConvertFromString(
                    string.IsNullOrWhiteSpace(value) ? "#FF202020" : value);
            }
            catch
            {
                return Color.FromRgb(32, 32, 32);
            }
        }
    }
}
