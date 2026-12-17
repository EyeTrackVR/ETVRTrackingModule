using Microsoft.Extensions.Logging;
using VRCFaceTracking.Core.Params.Data;
using VRCFaceTracking.Core.Params.Expressions;

namespace ETVRTrackingModule.ExpressionStrategies;

public class BaseParamMapper : IMappingStrategy
{
    protected ILogger _logger;
    protected Config _config;

    protected OneEuroFilter _leftOneEuroFilter;
    protected OneEuroFilter _rightOneEuroFilter;

    public BaseParamMapper(ILogger logger, Config config)
    {
        _leftOneEuroFilter = new OneEuroFilter(minCutoff: 0.1f, beta: 15.0f);
        _rightOneEuroFilter = new OneEuroFilter(minCutoff: 0.1f, beta: 15.0f);
        _logger = logger;
        _config = config;
    }

    public void UpdateConfig(Config config)
    {
        _config = config;
        _logger.LogInformation("config update: {}", config.ShouldEmulateEyeWiden);
    }

    public virtual void HandleOSCMessage(OSCMessage message)
    {
    }

    // ETVR sends its eyelid on the v2/EyeLid scale: 0 closed, 0.75 normally open,
    // up to ~0.95 wide. Unified Expressions splits that into Openness (1 = normally
    // open) and the EyeWide shape; VRCFT recombines them as
    // v2/EyeLid = Openness * 0.75 + EyeWide * 0.25. Passing the lid value straight
    // in as Openness left every eye ~25% too closed with EyeWide stuck at 0.
    protected const float LidNormalOpen = 0.75f;
    // ETVR caps its lid output at 0.95, so treat that as fully wide.
    protected const float LidFullWide = 0.95f;

    protected static (float openness, float wide) LidToUnified(float lid)
    {
        var openness = Math.Clamp(lid / LidNormalOpen, 0f, 1f);
        var wide = Math.Clamp((lid - LidNormalOpen) / (LidFullWide - LidNormalOpen), 0f, 1f);
        return (openness, wide);
    }

    // ETVR sends pupil dilation as 0..1, VRCFT wants a diameter in millimetres
    // (v2/PupilDiameter* = mm * 0.1). Same conversion as ETVR's own pyVRCFT output:
    // the pupil is 15% to 70% of an average 11.7 mm iris.
    protected static float DilationToMm(float dilation)
    {
        return 11.7f * (0.15f + Math.Clamp(dilation, 0f, 1f) * 0.55f);
    }

    protected static string GetParamToMap(string oscAddress)
    {
        var oscUrlSplit = oscAddress.Split("/");
        return oscUrlSplit[^1];
    }

    public virtual void UpdateVRCFTEyeData(ref UnifiedEyeData eyeData, ref UnifiedExpressionShape[] eyeShapes)
    {
    }

    private protected void _emulateEyeBrow(
        ref UnifiedExpressionShape[] eyeShapes,
        UnifiedExpressions eyebrowExpressionLowerrer,
        UnifiedExpressions eyebrowExpressionUpper,
        ref OneEuroFilter oneEuroFilter,
        float baseEyeOpenness,
        float riseThreshold,
        float lowerThreshold)
    {
        if (!_config.ShouldEmulateEyebrows)
            return;

        var filteredBaseOpenness = (float)oneEuroFilter.Filter(baseEyeOpenness, 1);
        if (filteredBaseOpenness >= riseThreshold)
        {
            eyeShapes[(int)eyebrowExpressionUpper].Weight = Utils.MathUtils.SmoothStep(
                riseThreshold,
                1,
                filteredBaseOpenness
            );
        }

        if (filteredBaseOpenness <= lowerThreshold)
        {
            eyeShapes[(int)eyebrowExpressionLowerrer].Weight = Utils.MathUtils.SmoothStep(
                lowerThreshold,
                1,
                filteredBaseOpenness
            );
        }
    }
}