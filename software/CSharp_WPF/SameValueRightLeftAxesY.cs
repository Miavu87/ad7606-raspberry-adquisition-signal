namespace ScottPlot.AxisRules;

public class SameValueRightLeftAxesY(IYAxis leftAxis, IYAxis rightAxis, double ySameValue) : IAxisRule
{
    public readonly IYAxis YLeftAxis = leftAxis;
    public readonly IYAxis YRightAxis = rightAxis;
    readonly double YValue = ySameValue;

    public void Apply(RenderPack rp, bool beforeLayout)
    {
        double proportionalValueRight = (YValue - YRightAxis.Min) / YRightAxis.Range.Span;
        double newMinLeft = YValue - YLeftAxis.Range.Span * proportionalValueRight;
        double newMaxLeft = newMinLeft + YLeftAxis.Range.Span;

        YLeftAxis.Min = newMinLeft;
        YLeftAxis.Max = newMaxLeft;
    }
}
