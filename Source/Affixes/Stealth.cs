public class Stealth : Affix
{
    private const int STEALTH_ALPHA = 60;

    public Stealth(Wolf unit) : base(unit)
    {
        Name = $"{Colors.COLOR_GREY}Stealth|r";
    }

    public override void Apply()
    {
        Unit.Unit.SetVertexColor(150, 120, 255, STEALTH_ALPHA);
        base.Apply();
    }

    public override void Remove()
    {
        Unit.Unit.SetVertexColor(150, 120, 255, 255);
        base.Remove();
    }

    public override void Pause(bool pause)
    {
        // no logic needed atm
    }

}
