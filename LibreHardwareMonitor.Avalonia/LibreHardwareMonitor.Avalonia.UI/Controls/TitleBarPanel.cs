// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace LibreHardwareMonitor.Avalonia.UI.Controls;

/// <summary>
/// Lays out tools in the title bar of a window: the first child in the middle of the window where it fits, the second and the
/// third at the right end. What does not fit moves to lines below the title bar.
/// </summary>
/// <remarks>
/// <para>The panel takes three children: the center, the tools and the end. The center gets the room that is left, between its
/// <see cref="Layoutable.MinWidth"/> and <see cref="Layoutable.MaxWidth"/>, so a text box in it can shrink.</para>
/// <para>When the tools do not fit next to the center, the panel takes the pseudo class <c>:compact</c>, which styles use to make
/// the tools narrower. When they do not fit even then, they move below the title bar in their full width, and in still narrower
/// windows the center moves there too.</para>
/// </remarks>
public class TitleBarPanel : Panel
{
    /// <summary>
    /// Defines the <see cref="TitleBarHeight"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TitleBarHeightProperty =
        AvaloniaProperty.Register<TitleBarPanel, double>(nameof(TitleBarHeight), 40);

    /// <summary>
    /// Defines the <see cref="TitleBarStart"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TitleBarStartProperty =
        AvaloniaProperty.Register<TitleBarPanel, double>(nameof(TitleBarStart));

    /// <summary>
    /// Defines the <see cref="TitleBarEnd"/> property.
    /// </summary>
    public static readonly StyledProperty<double> TitleBarEndProperty =
        AvaloniaProperty.Register<TitleBarPanel, double>(nameof(TitleBarEnd));

    /// <summary>
    /// Defines the <see cref="Spacing"/> property.
    /// </summary>
    public static readonly StyledProperty<double> SpacingProperty =
        AvaloniaProperty.Register<TitleBarPanel, double>(nameof(Spacing), 8);

    private double _centerWidth;
    private bool _centerInTitleBar;
    private bool _toolsInTitleBar;

    static TitleBarPanel()
    {
        AffectsMeasure<TitleBarPanel>(TitleBarHeightProperty, TitleBarStartProperty, TitleBarEndProperty, SpacingProperty);
    }

    /// <summary>
    /// Gets or sets the height of the title bar, the first line of the panel.
    /// </summary>
    public double TitleBarHeight
    {
        get { return GetValue(TitleBarHeightProperty); }
        set { SetValue(TitleBarHeightProperty, value); }
    }

    /// <summary>
    /// Gets or sets the room at the left end of the title bar that the window keeps for its icon and title.
    /// </summary>
    public double TitleBarStart
    {
        get { return GetValue(TitleBarStartProperty); }
        set { SetValue(TitleBarStartProperty, value); }
    }

    /// <summary>
    /// Gets or sets the room at the right end of the title bar that the window keeps for its caption buttons.
    /// </summary>
    public double TitleBarEnd
    {
        get { return GetValue(TitleBarEndProperty); }
        set { SetValue(TitleBarEndProperty, value); }
    }

    /// <summary>
    /// Gets or sets the gap between the children, and between the lines below the title bar.
    /// </summary>
    public double Spacing
    {
        get { return GetValue(SpacingProperty); }
        set { SetValue(SpacingProperty, value); }
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children.Count != 3)
            return base.MeasureOverride(availableSize);

        Control center = Children[0];
        Control tools = Children[1];
        Control end = Children[2];
        double width = double.IsFinite(availableSize.Width) ? availableSize.Width : 0;

        end.Measure(Size.Infinity);

        // The room for the center and the tools: between the icon and title of the window and the end, less the gaps around them.
        double room = width - TitleBarStart - end.DesiredSize.Width - TitleBarEnd - 3 * Spacing;
        bool Fits(double toolsWidth) => room - toolsWidth >= center.MinWidth;

        // The tools stay in the title bar in their full width, else compact, else they move below in their full width.
        double toolsWidth = MeasureTools(tools, false);
        _toolsInTitleBar = Fits(toolsWidth);
        if (!_toolsInTitleBar)
        {
            _toolsInTitleBar = Fits(MeasureTools(tools, true));
            if (!_toolsInTitleBar)
                MeasureTools(tools, false);
        }

        double centerRoom = room - (_toolsInTitleBar ? ToolsWidth(tools) : 0);
        _centerInTitleBar = centerRoom >= center.MinWidth;
        _centerWidth = Math.Min(_centerInTitleBar ? centerRoom : width - 2 * Spacing, center.MaxWidth);
        center.Measure(new Size(_centerWidth, double.PositiveInfinity));

        return new Size(width, TitleBarHeight + PlaceBelow(width, false));
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Children.Count != 3)
            return base.ArrangeOverride(finalSize);

        Control center = Children[0];
        Control tools = Children[1];
        Control end = Children[2];
        double right = finalSize.Width - TitleBarEnd - Spacing;

        right = PlaceInTitleBar(end, right) - Spacing;
        if (_toolsInTitleBar && tools.IsVisible)
            right = PlaceInTitleBar(tools, right) - Spacing;

        // In the middle of the window where it fits, else as close to it as the room allows.
        if (_centerInTitleBar)
        {
            double left = TitleBarStart + Spacing;
            double x = Math.Clamp((finalSize.Width - _centerWidth) / 2, left, Math.Max(left, right - _centerWidth));
            center.Arrange(new Rect(x, (TitleBarHeight - center.DesiredSize.Height) / 2, _centerWidth, center.DesiredSize.Height));
        }

        PlaceBelow(finalSize.Width, true);
        return finalSize;
    }

    /// <summary>
    /// Shows the tools in their full or their compact form and measures them.
    /// </summary>
    /// <param name="tools">The tools.</param>
    /// <param name="compact">True for the compact form.</param>
    /// <returns>The room the tools take in the title bar, with the gap before them.</returns>
    private double MeasureTools(Control tools, bool compact)
    {
        if (PseudoClasses.Contains(":compact") != compact)
        {
            // Styles change elements deep inside the tools, which the tools do not notice until they measure everything again.
            PseudoClasses.Set(":compact", compact);
            LayoutHelper.InvalidateSelfAndChildrenMeasure(tools);
        }

        tools.Measure(Size.Infinity);
        return ToolsWidth(tools);
    }

    /// <summary>
    /// Gets the room the tools take in the title bar, with the gap before them.
    /// </summary>
    /// <param name="tools">The tools.</param>
    /// <returns>The width, or 0 while the tools are hidden.</returns>
    private double ToolsWidth(Control tools)
    {
        return tools.IsVisible ? tools.DesiredSize.Width + Spacing : 0;
    }

    /// <summary>
    /// Places a child in the title bar, centered in its height, with its right edge at a position.
    /// </summary>
    /// <param name="child">The child.</param>
    /// <param name="right">The position of its right edge.</param>
    /// <returns>The position of its left edge.</returns>
    private double PlaceInTitleBar(Control child, double right)
    {
        Size size = child.DesiredSize;
        child.Arrange(new Rect(right - size.Width, (TitleBarHeight - size.Height) / 2, size.Width, size.Height));
        return right - size.Width;
    }

    /// <summary>
    /// Places the children that do not fit in the title bar on lines below it, from left to right.
    /// </summary>
    /// <param name="width">The width of the panel.</param>
    /// <param name="arrange">True to arrange the children, false to measure only.</param>
    /// <returns>The height of the lines below the title bar.</returns>
    private double PlaceBelow(double width, bool arrange)
    {
        // The controls in the title bar keep about half a gap to its lower edge, so the first line starts half a gap below it.
        double top = TitleBarHeight + Spacing / 2;
        double x = Spacing;
        double y = top;
        double lineHeight = 0;
        bool any = false;

        foreach (Control child in Below())
        {
            Size size = new(child == Children[0] ? _centerWidth : child.DesiredSize.Width, child.DesiredSize.Height);
            if (x > Spacing && x + size.Width > width - Spacing)
            {
                x = Spacing;
                y += lineHeight + Spacing;
                lineHeight = 0;
            }

            if (arrange)
                child.Arrange(new Rect(new Point(x, y), size));

            x += size.Width + Spacing;
            lineHeight = Math.Max(lineHeight, size.Height);
            any = true;
        }

        return any ? y + lineHeight - TitleBarHeight : 0;
    }

    /// <summary>
    /// Gets the children that do not fit in the title bar, in the order they take below it.
    /// </summary>
    /// <returns>The center and the tools, where they do not fit.</returns>
    private IEnumerable<Control> Below()
    {
        if (!_centerInTitleBar)
            yield return Children[0];

        if (!_toolsInTitleBar && Children[1].IsVisible)
            yield return Children[1];
    }
}
