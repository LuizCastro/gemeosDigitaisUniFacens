using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Iluminação da maquete de acordo com o horário (gêmeo digital):
///  - posição do sol calculada para a FACENS (Sorocaba) pela data/hora;
///  - cor/intensidade do sol e luz ambiente por elevação solar;
///  - à noite: feixes dos postes acendem e parte das janelas dos prédios acende.
/// Modos: hora real do computador, hora manual (ex.: para gravar o vídeo) ou dia acelerado.
/// A direção do sol acompanha a rotação da maquete (o "norte" gira junto com ela).
/// </summary>
[ExecuteAlways]
public class DayNightController : MonoBehaviour
{
    public enum Mode { HoraReal, Manual, Acelerado }

    [Header("Horário")]
    public Mode mode = Mode.HoraReal;
    [Range(0f, 24f)] public float manualHour = 15f;
    [Tooltip("Horas simuladas por segundo no modo Acelerado")]
    public float hoursPerSecond = 0.1f; // 0,1 h/s = um dia em 4 minutos

    [Header("Local (FACENS - Sorocaba/SP)")]
    public float latitude = -23.47f;
    public float longitude = -47.43f;
    public float utcOffset = -3f;
    [Tooltip("Rotação (graus) entre o eixo +Z da maquete e o norte geográfico")]
    public float northOffset = 0f;

    [Header("Referências")]
    public Light sun;
    public Transform maquete;
    [Tooltip("Material dos feixes de luz dos postes (Luz_Poste)")]
    public Material lampBeam;
    [Tooltip("Faróis/lanternas dos carros em movimento e o facho projetado na pista")]
    public Material carHeadlights;
    public Material carTaillights;
    public Material carBeam;

    [Header("Aparência")]
    public float maxSunIntensity = 1.3f;
    public Color noonColor = new Color(1f, 0.96f, 0.9f);
    public Color horizonColor = new Color(1f, 0.6f, 0.35f);
    public Color moonColor = new Color(0.55f, 0.65f, 1f);
    public float moonIntensity = 0.18f;
    public Color dayAmbient = new Color(0.55f, 0.58f, 0.62f);
    public Color nightAmbient = new Color(0.07f, 0.08f, 0.14f);
    public Color windowLightColor = new Color(1f, 0.82f, 0.55f);
    [Range(0f, 1f)] public float lampBeamAlpha = 0.1f;
    public bool showLabel = true;

    static readonly int NightId = Shader.PropertyToID("_FacensNight");
    static readonly int WindowColorId = Shader.PropertyToID("_FacensWindowColor");

    float _simHour = 12f;
    DateTime _date;
    public float CurrentHour { get; private set; }
    public float Night { get; private set; }
    /// <summary>Segundos simulados por segundo real (1 na hora real/manual; maior no modo acelerado).</summary>
    public float SimSecondsPerSecond => mode == Mode.Acelerado ? hoursPerSecond * 3600f : 1f;

    void OnEnable() { _simHour = manualHour; Apply(); }

    void Update()
    {
        if (mode == Mode.Acelerado && Application.isPlaying)
            _simHour = Mathf.Repeat(_simHour + hoursPerSecond * Time.deltaTime, 24f);
        Apply();
    }

    void OnDisable()
    {
        Shader.SetGlobalFloat(NightId, 0f);
    }

    public void SetManualHour(float hour)
    {
        mode = Mode.Manual;
        manualHour = Mathf.Repeat(hour, 24f);
        Apply();
    }

    void Apply()
    {
        var now = DateTime.Now;
        _date = now;
        switch (mode)
        {
            case Mode.HoraReal: CurrentHour = now.Hour + now.Minute / 60f + now.Second / 3600f; break;
            case Mode.Manual: CurrentHour = manualHour; break;
            default: CurrentHour = _simHour; break;
        }

        SolarPosition(_date.DayOfYear, CurrentHour, out float elevation, out float azimuth);

        // Direção do sol em relação à maquete (x = leste, y = cima, z = norte)
        float el = elevation * Mathf.Deg2Rad, az = azimuth * Mathf.Deg2Rad;
        var toSun = new Vector3(Mathf.Cos(el) * Mathf.Sin(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Cos(az));
        var frame = (maquete ? Quaternion.Euler(0, maquete.eulerAngles.y, 0) : Quaternion.identity) * Quaternion.Euler(0, northOffset, 0);

        // 0 com o sol 6° acima do horizonte, 1 com o sol 6° abaixo
        Night = 1f - Mathf.Clamp01((elevation + 6f) / 12f);
        float day = Mathf.Clamp01(Mathf.Sin(el) * 3f);

        if (sun)
        {
            if (elevation > -2f)
            {
                sun.transform.rotation = frame * Quaternion.LookRotation(-toSun);
                sun.color = Color.Lerp(horizonColor, noonColor, Mathf.Clamp01(elevation / 25f));
                sun.intensity = Mathf.Max(maxSunIntensity * day, moonIntensity * Night);
            }
            else
            {
                // "Lua": luz fraca e azulada vinda do alto, oposta ao sol
                var moonDir = new Vector3(-toSun.x, Mathf.Abs(toSun.y) + 0.6f, -toSun.z).normalized;
                sun.transform.rotation = frame * Quaternion.LookRotation(-moonDir);
                sun.color = moonColor;
                sun.intensity = moonIntensity;
            }
        }

        // Luz ambiente
        var amb = Color.Lerp(dayAmbient, nightAmbient, Night);
        if (elevation > -6f && elevation < 10f) amb = Color.Lerp(amb, amb * new Color(1f, 0.85f, 0.75f), 0.5f);
        // Gradiente: luz do céu (de cima, azulada) + base mais fraca vinda do chão/horizonte
        var sh = new SphericalHarmonicsL2();
        sh.AddAmbientLight(amb * 0.7f);
        var skyLight = Color.Lerp(new Color(0.5f, 0.62f, 0.85f), new Color(0.05f, 0.07f, 0.16f), Night);
        sh.AddDirectionalLight(Vector3.up, skyLight, 0.9f);
        sh.AddDirectionalLight(Vector3.down, amb * new Color(0.75f, 0.7f, 0.6f), 0.25f);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = amb;
        RenderSettings.ambientProbe = sh;

        // Janelas acesas e feixes dos postes
        Shader.SetGlobalFloat(NightId, Night);
        Shader.SetGlobalColor(WindowColorId, windowLightColor * 1.4f);
        // Faróis dos carros circulando: acendem ao anoitecer
        float lightsOn = Mathf.Clamp01((Night - 0.15f) / 0.5f);
        if (carHeadlights) { carHeadlights.EnableKeyword("_EMISSION"); carHeadlights.SetColor("_EmissionColor", new Color(1f, 0.95f, 0.8f) * 3f * lightsOn); }
        if (carTaillights) { carTaillights.EnableKeyword("_EMISSION"); carTaillights.SetColor("_EmissionColor", new Color(1f, 0.05f, 0.03f) * 2.5f * lightsOn); }
        if (carBeam)
        {
            carBeam.SetColor("_BaseColor", new Color(1f, 0.93f, 0.75f, 0.55f * lightsOn));
            carBeam.SetShaderPassEnabled("UniversalForward", lightsOn > 0.01f);
        }

        if (lampBeam)
        {
            var c = new Color(1f, 0.9f, 0.6f, lampBeamAlpha * Night);
            lampBeam.SetColor("_BaseColor", c);
            // de dia o feixe não é desenhado (evita reflexo especular no material transparente)
            lampBeam.SetShaderPassEnabled("UniversalForward", Night > 0.01f);
            if (Night > 0.01f)
            {
                lampBeam.EnableKeyword("_EMISSION");
                lampBeam.SetColor("_EmissionColor", new Color(1f, 0.85f, 0.5f) * Night * 0.12f);
            }
            else
            {
                lampBeam.DisableKeyword("_EMISSION");
                lampBeam.SetColor("_EmissionColor", Color.black);
            }
        }
    }

    /// <summary>Posição solar (algoritmo simplificado da NOAA). Elevação e azimute (a partir do norte, sentido horário) em graus.</summary>
    void SolarPosition(int dayOfYear, float localHour, out float elevation, out float azimuth)
    {
        float g = 2f * Mathf.PI / 365f * (dayOfYear - 1 + (localHour - 12f) / 24f);
        float eqTime = 229.18f * (0.000075f + 0.001868f * Mathf.Cos(g) - 0.032077f * Mathf.Sin(g)
                       - 0.014615f * Mathf.Cos(2 * g) - 0.040849f * Mathf.Sin(2 * g));
        float decl = 0.006918f - 0.399912f * Mathf.Cos(g) + 0.070257f * Mathf.Sin(g) - 0.006758f * Mathf.Cos(2 * g)
                     + 0.000907f * Mathf.Sin(2 * g) - 0.002697f * Mathf.Cos(3 * g) + 0.00148f * Mathf.Sin(3 * g);
        float timeOffset = eqTime + 4f * longitude - 60f * utcOffset;
        float tst = localHour * 60f + timeOffset;
        float ha = (tst / 4f - 180f) * Mathf.Deg2Rad;
        float lat = latitude * Mathf.Deg2Rad;

        float cosZen = Mathf.Sin(lat) * Mathf.Sin(decl) + Mathf.Cos(lat) * Mathf.Cos(decl) * Mathf.Cos(ha);
        elevation = 90f - Mathf.Acos(Mathf.Clamp(cosZen, -1f, 1f)) * Mathf.Rad2Deg;
        // azimute a partir do sul (positivo para oeste) -> converte para a partir do norte
        float azSouth = Mathf.Atan2(Mathf.Sin(ha), Mathf.Cos(ha) * Mathf.Sin(lat) - Mathf.Tan(decl) * Mathf.Cos(lat)) * Mathf.Rad2Deg;
        azimuth = Mathf.Repeat(azSouth + 180f, 360f);
    }

    void OnGUI()
    {
        if (!showLabel || !Application.isPlaying) return;
        int h = Mathf.FloorToInt(CurrentHour), m = Mathf.FloorToInt((CurrentHour - h) * 60f);
        string modo = mode == Mode.HoraReal ? "hora real" : mode == Mode.Manual ? "manual" : "acelerado";
        GUI.Label(new Rect(12, 10, 360, 24), $"Horário da maquete: {h:00}:{m:00} ({modo})   [ ] ajusta  T real  L acelerado");
    }
}
