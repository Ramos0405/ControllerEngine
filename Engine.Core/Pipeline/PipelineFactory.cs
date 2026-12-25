using Engine.Contracts;
using Engine.Core.Pipeline.Curves;
using Engine.Core.Pipeline.Stages;
using Engine.Core.State;

namespace Engine.Core.Pipeline;

public static class PipelineFactory
{
    /// <summary>Lanza ArgumentException si la configuración no es válida.</summary>
    public static ProcessingPipeline Build(EngineConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        var stages = new List<IPipelineStage>
        {
            new StickDeadzoneStage(Deadzone(config.LeftStick), Deadzone(config.RightStick)),
        };

        if (config.Smoothing.Enabled)
        {
            stages.Add(new StickSmoothingStage(new OneEuroSettings(
                config.Smoothing.MinCutoff, config.Smoothing.Beta, config.Smoothing.DCutoff)));
        }

        stages.Add(new StickCurveStage(Curve(config.LeftStick.Curve), Curve(config.RightStick.Curve),
            config.LeftStick.AntiDeadzone, config.RightStick.AntiDeadzone));
        stages.Add(new TriggerStage(Trigger(config.LeftTrigger), Trigger(config.RightTrigger)));

        var assist = new AimAssistStage(config.AimAssist, config.RightStick.AntiDeadzone); // valida aunque esté apagada
        if (config.AimAssist.Enabled) stages.Add(assist);

        // Antes del remapeo: los botones que activan estas capas son siempre los físicos.
        var ads = new AdsBlend(config.Ads);
        if (config.Ads.Enabled) stages.Add(new AdsStage(ads, config.Ads.Sensitivity, config.RightStick.AntiDeadzone));
        if (config.Gyro.Enabled) stages.Add(new GyroAimStage(config.Gyro, ads));

        var maps = BuildMaps(config.ButtonMap);
        if (maps.Length > 0) stages.Add(new ButtonRemapStage(maps));

        if (config.Turbo.Count > 0)
        {
            stages.Add(new TurboStage(
                config.Turbo.Select(t => (ButtonParsing.Single(t.Button, "el turbo"), t.RateHz)).ToArray()));
        }

        if (config.Macros.Count > 0)
            stages.Add(new MacroStage(config.Macros));

        return new ProcessingPipeline(stages.ToArray());
    }

    private static StickDeadzone Deadzone(StickConfig s) => new(s.Deadzone, s.OuterLimit, s.CenterX, s.CenterY);

    private static TriggerSettings Trigger(TriggerConfig t) => new(t.Min, t.Max, Curve(t.Curve));

    private static IResponseCurve Curve(CurveConfig c) => ResponseCurveFactory.Create(c);

    private static (ControllerButtons Source, ControllerButtons Target)[] BuildMaps(List<ButtonMapConfig> list)
    {
        var maps = new List<(ControllerButtons Source, ControllerButtons Target)>();
        foreach (ButtonMapConfig m in list)
        {
            if (!Enum.TryParse(m.Source, out ControllerButtons source) || source == ControllerButtons.None)
                throw new ArgumentException($"Botón de origen inválido: '{m.Source}'.");
            if (!Enum.TryParse(m.Target, out ControllerButtons target))
                throw new ArgumentException($"Botón de destino inválido: '{m.Target}'.");
            if (maps.Any(x => x.Source == source))
                throw new ArgumentException($"El botón '{m.Source}' está cambiado más de una vez.");
            maps.Add((source, target));
        }
        return maps.ToArray();
    }
}