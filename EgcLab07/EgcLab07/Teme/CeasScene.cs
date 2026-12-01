// Varianta A: ceasul
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace Egc;

/// <summary>
/// Tema (varianta A): un ceas analogic desenat în întregime de un fragment shader (Shaders/clock.frag),
/// pe un singur dreptunghi (Quad) transparent în afara cadranului.
/// C# calculează doar valori și le trimite ca uniforme: unghiurile acelor (din timpul de JOC),
/// tema de zi / noapte (Tween), culoarea secundarului (Tween), vizibilitatea secundarului.
///   Space = zi / noapte (lin)   S = arată / ascunde secundarul   C = altă culoare pentru secundar
///   ↑ ↓ ← → = parametrii materialului (grosimea acelor, lungimea gradațiilor)
/// </summary>
public sealed class CeasScene : Scene
{
    private const string ToggleTheme = "ceas: zi / noapte";
    private const string ToggleSeconds = "ceas: arată / ascunde secundarul";
    private const string NewAccent = "ceas: altă culoare pentru secundar";

    private const float TickJumpDuration = 0.18f;   // cât durează săritura secundarului (EaseOut)
    private const float ThemeDuration = 1.0f;       // cât durează trecerea zi <-> noapte
    private const float AccentDuration = 0.6f;

    private Material _face = null!;
    private Tween _night = null!;    // Tween.Float: 0 = zi, 1 = noapte
    private Tween _accent = null!;   // Tween pe o culoare (Vector3)
    private bool _isNight;
    private bool _showSeconds = true;

    // Ora afișată: secunde de la miezul nopții, în timp de JOC (pornește de la ora calculatorului).
    private double _timeOfDay;
    private float _hourAngle, _minuteAngle, _secondAngle;

    private readonly Random _random = new(11);

    public override string Name => "ceas";

    public override IEnumerable<string> ActionNames => new[] { ToggleTheme, ToggleSeconds, NewAccent };

    public override string Status
    {
        get
        {
            int total = (int)(_timeOfDay % 86400.0);
            return $"{total / 3600:D2}:{total / 60 % 60:D2}:{total % 60:D2} | {(_isNight ? "noapte" : "zi")}";
        }
    }

    protected override void Load(Input input)
    {
        CameraPosition = new Vector3(0.0f, 2.0f, 6.2f);
        CameraTarget = new Vector3(0.0f, 2.0f, 0.0f);

        input.Bind(ToggleTheme, Keys.Space);
        input.Bind(ToggleSeconds, Keys.S);
        input.Bind(NewAccent, Keys.C);

        Mesh grid = AddMesh(Shapes.Grid(10, 1.0f, new Color4(0.30f, 0.33f, 0.38f, 1.0f)));
        Mesh quad = AddMesh(Shapes.Quad(4.0f, 4.0f));

        AddObject("podea", grid);

        // Materialul: programul (procedural.vert + clock.frag) și uniformele lui.
        // Param = uniformă reglabilă cu săgețile: nume, minim, maxim, valoare inițială.
        _face = AddMaterial("ceas", "procedural.vert", "clock.frag")
            .Param("uHandWidth", 0.008f, 0.04f, 0.018f)
            .Param("uTickLength", 0.04f, 0.2f, 0.1f);
        _face.Transparent = true;   // în afara cadranului alfa = 0

        var accent = new Vector3(0.90f, 0.20f, 0.20f);
        _face.Uniforms.Set("uAccent", accent);
        _face.Uniforms.Set("uTickCount", 60);
        _face.Uniforms.Set("uNight", 0.0f);
        _face.Uniforms.Set("uShowSeconds", true);

        _night = Tween.Float(0.0f, 0.0f, ThemeDuration, Easing.EaseInOut);
        _accent = new Tween(accent, accent, AccentDuration, Easing.EaseInOut);

        _timeOfDay = DateTime.Now.TimeOfDay.TotalSeconds;

        AddObject("cadran", quad, _face).Transform.Position = new Vector3(0.0f, 2.0f, 0.0f);

        UpdateAngles();
        PushUniforms();
    }

    public override void Update(float dt, Input input)
    {
        base.Update(dt, input);

        if (input.WasPressed(ToggleTheme))
        {
            _isNight = !_isNight;
            _night.GoTo(_isNight ? 1.0f : 0.0f, ThemeDuration);   // pornește din valoarea curentă: se poate răzgândi la jumătate
            ConsolePanel.PrintMessage(_isNight ? "tema: noapte" : "tema: zi");
        }
        if (input.WasPressed(ToggleSeconds))
        {
            _showSeconds = !_showSeconds;
            ConsolePanel.PrintMessage(_showSeconds ? "secundar: vizibil" : "secundar: ascuns");
        }
        if (input.WasPressed(NewAccent))
        {
            _accent.GoTo(RandomColor(), AccentDuration);
        }

        // Tot ce se mișcă primește doar timpul de joc (dt): pauza și scara timpului funcționează.
        _night.Update(dt);
        _accent.Update(dt);
        _timeOfDay = (_timeOfDay + dt) % 86400.0;

        UpdateAngles();
        PushUniforms();
    }

    /// <summary>Unghiurile acelor, în grade de la ora 12, în sensul acelor de ceasornic.</summary>
    private void UpdateAngles()
    {
        // Orarul face un tur în 12 h, minutarul în 1 h; ambele se mișcă continuu.
        _hourAngle = (float)(_timeOfDay / 43200.0 % 1.0) * 360.0f;
        _minuteAngle = (float)(_timeOfDay / 3600.0 % 1.0) * 360.0f;

        // Secundarul "sare": la începutul fiecărei secunde pleacă din poziția anterioară și ajunge
        // în cea nouă în TickJumpDuration secunde, cu EaseOut (pornește repede, frânează), apoi stă.
        double inMinute = _timeOfDay % 60.0;
        double whole = Math.Floor(inMinute);
        float u = MathF.Min((float)(inMinute - whole) / TickJumpDuration, 1.0f);
        float position = (float)whole - 1.0f + Easing.EaseOut(u);   // în secunde (poate fi -1: shaderul acceptă orice unghi)
        _secondAngle = position * 6.0f;
    }

    /// <summary>Copiază starea în uniformele materialului (la fiecare cadru).</summary>
    private void PushUniforms()
    {
        _face.Uniforms.Set("uHourAngle", _hourAngle);
        _face.Uniforms.Set("uMinuteAngle", _minuteAngle);
        _face.Uniforms.Set("uSecondAngle", _secondAngle);
        _face.Uniforms.Set("uNight", _night.Scalar);
        _face.Uniforms.Set("uAccent", _accent.Value);
        _face.Uniforms.Set("uShowSeconds", _showSeconds);
    }

    /// <summary>O culoare vie, aleatoare: nuanță oarecare, saturație și luminozitate mari.</summary>
    private Vector3 RandomColor()
    {
        Color4 c = ColorUtil.FromHsv(_random.NextSingle(), 0.6f + 0.35f * _random.NextSingle(), 0.95f);
        return new Vector3(c.R, c.G, c.B);
    }

    public override IEnumerable<string> Describe()
    {
        foreach (string line in base.Describe()) yield return line;
        yield return $"Ora            : {Status}";
        yield return $"Unghiuri       : orar {_hourAngle:F1}°   minutar {_minuteAngle:F1}°   secundar {_secondAngle:F1}°";
        yield return $"Tema           : {(_isNight ? "noapte" : "zi")}   uNight = {_night.Scalar:F2}";
        yield return $"Secundar       : {(_showSeconds ? "vizibil" : "ascuns")}   culoare {UniformSet.Format(_accent.Value)}";
    }
}
