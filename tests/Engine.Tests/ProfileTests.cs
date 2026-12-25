using System.Text.Json;
using Engine.Contracts;
using Engine.Core.Configuration;
using Engine.Core.Runtime;

namespace Engine.Tests;

public sealed class ProfileTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("ce-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static EngineConfig WithBeta(float beta) => new() { Smoothing = new() { Beta = beta } };

    private (ProfileManager Manager, ControllerRuntime Runtime) Create()
    {
        ProfilesConfig data = ConfigStore.Load(_folder);
        var runtime = new ControllerRuntime(data.Profiles.First(p => p.Name == data.Active).Config, null);
        return (new ProfileManager(runtime, data, d => ConfigStore.Save(d, _folder)), runtime);
    }

    [Fact]
    public void Rechaza_un_boton_cambiado_dos_veces() => Assert.Throws<ArgumentException>(() =>
        ControllerRuntime.Validate(new EngineConfig
        {
            ButtonMap = [new() { Source = "Cross", Target = "Circle" }, new() { Source = "Cross", Target = "Square" }],
        }));

    [Fact]
    public void Hereda_una_sola_vez_los_datos_de_ControllerEngine()
    {
        string old = Directory.CreateDirectory(Path.Combine(_folder, "ControllerEngine")).FullName;
        File.WriteAllText(Path.Combine(old, "profiles.json"), "antes");
        string current = ConfigStore.InheritOldFolder(_folder), file = Path.Combine(current, "profiles.json");
        Assert.Equal("CT3", Path.GetFileName(current));
        Assert.Equal("antes", File.ReadAllText(file));

        File.WriteAllText(file, "nuevo");
        ConfigStore.InheritOldFolder(_folder);
        Assert.Equal("nuevo", File.ReadAllText(file));
        Assert.Equal("antes", File.ReadAllText(Path.Combine(old, "profiles.json")));
    }

    [Fact]
    public void Migra_el_config_json_antiguo_sin_borrarlo()
    {
        string old = Path.Combine(_folder, "config.json");
        File.WriteAllText(old, """{ "leftStick": { "deadzone": 0.2 }, "buttonMap": [] }""");
        ProfilesConfig p = ConfigStore.Load(_folder);
        Assert.Equal(0.2f, Assert.Single(p.Profiles).Config.LeftStick.Deadzone);
        Assert.True(File.Exists(old));
    }

    [Fact]
    public void Un_archivo_danado_se_aparta_y_no_se_pierde()
    {
        File.WriteAllText(Path.Combine(_folder, "profiles.json"), "{ roto");
        Assert.Single(ConfigStore.Load(_folder).Profiles);
        Assert.Equal("{ roto", File.ReadAllText(Path.Combine(_folder, "profiles.json.bad")));
    }

    [Fact]
    public void Cambia_al_perfil_del_juego_y_vuelve_al_salir()
    {
        var (m, runtime) = Create();
        m.Execute(new(ProfileAction.Create, "Shooter"));
        m.SaveConfig(WithBeta(25), "Shooter");
        m.Execute(new(ProfileAction.SetGames, "Shooter", Games: ["Juego.exe"]));
        m.Execute(new(ProfileAction.Select, ProfilesConfig.DefaultName));
        Assert.Equal(10, runtime.Config.Smoothing.Beta);

        m.OnForegroundChanged("JUEGO");
        Assert.Equal("Shooter", m.Describe().Current);
        Assert.Equal(25, runtime.Config.Smoothing.Beta);

        m.OnForegroundChanged("explorer");
        Assert.Equal(ProfilesConfig.DefaultName, m.Describe().Current);
        Assert.Equal(10, runtime.Config.Smoothing.Beta);
    }

    [Fact]
    public void Guardar_en_otro_perfil_no_toca_el_que_se_esta_usando()
    {
        var (m, runtime) = Create();
        m.Execute(new(ProfileAction.Create, "Otro"));
        m.SaveConfig(WithBeta(20), ProfilesConfig.DefaultName);
        Assert.Equal(10, runtime.Config.Smoothing.Beta);

        ProfilesConfig disk = ConfigStore.Load(_folder);
        Assert.Equal(20, disk.Profiles.Single(p => p.Name == ProfilesConfig.DefaultName).Config.Smoothing.Beta);
    }

    [Fact]
    public void Borrar_y_renombrar_mantienen_siempre_un_perfil_valido()
    {
        var (m, _) = Create();
        Assert.Throws<ArgumentException>(() => m.Execute(new(ProfileAction.Delete, ProfilesConfig.DefaultName)));
        m.Execute(new(ProfileAction.Create, "B"));
        Assert.Throws<ArgumentException>(() => m.Execute(new(ProfileAction.Create, "b")));
        m.Execute(new(ProfileAction.Rename, "B", NewName: "C"));
        Assert.Equal(("C", "C"), (m.Describe().Current, m.Describe().Base));
        m.Execute(new(ProfileAction.Delete, "C"));
        Assert.Equal(ProfilesConfig.DefaultName, m.Describe().Current);
    }

    [Theory]
    [InlineData("""{ "feedback": { "lightColor": "rojo" } }""")]
    [InlineData("""{ "feedback": null }""")]
    [InlineData("""{ "smoothing": null }""")]
    [InlineData("""{ "leftStick": { "curve": null } }""")]
    [InlineData("""{ "macros": [null] }""")]
    [InlineData("""{ "buttonMap": [null] }""")]
    [InlineData("""{ "gyro": { "enabled": true, "sensitivity": 99 } }""")]
    [InlineData("""{ "leftTrigger": { "effect": { "strength": 3 } } }""")]
    public void Rechaza_valores_fuera_de_rango(string json)
    {
        EngineConfig c = JsonSerializer.Deserialize<EngineConfig>(json, PipeProtocol.Json)!;
        Assert.ThrowsAny<ArgumentException>(() => ControllerRuntime.Validate(c));
    }

    [Fact]
    public void La_vibracion_respeta_la_fuerza_y_la_bateria_baja_pone_luz_roja()
    {
        var c = new EngineConfig { Feedback = new() { RumbleStrength = 0.5f, LightColor = "#0A0B0C" } };
        var normal = ControllerRuntime.BuildFeedback(c, 200, 100, batteryLow: false);
        Assert.Equal((100, 50, 10, 11, 12), (normal.LargeMotor, normal.SmallMotor, normal.Red, normal.Green, normal.Blue));
        Assert.Equal((255, 0), (ControllerRuntime.BuildFeedback(c, 0, 0, batteryLow: true) is var low ? low.Red : 0, low.Green));
    }
}
