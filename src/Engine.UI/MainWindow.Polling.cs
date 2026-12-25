using Engine.Contracts;
using Engine.Core.Calibration;

namespace Engine.UI;

// Página "Medir": frecuencia real del mando.
public partial class MainWindow
{
    private const int PollingRowsShown = 6;
    private readonly List<PollingResult> _pollingHistory = PollingHistory.Load();

    private void InitPolling()
    {
        PollingButton.Click += (_, _) =>
        {
            if (!ControllerReady()) return;
            SetPolling(true);
            _ = _client.SendAsync(new StartPollingTestMessage());
        };
        ShowPollingHistory();
    }

    private void SetPolling(bool running)
    {
        PollingButton.IsEnabled = !running;
        PollingButton.Content = running ? "Midiendo…" : $"Medir {PollingTest.DefaultSeconds:F0} segundos";
    }

    private void OnPollingResult(PollingResultMessage m)
    {
        SetPolling(false);
        if (m.Result is not { } r)
        {
            PollingText.Text = "No llegaron datos suficientes. Mueve el mando, comprueba el cable y repite.";
            return;
        }

        string text = $"{r.Hz:F0} Hz. Un movimiento tuyo espera de media {r.MedianMs / 2:F2} ms hasta la siguiente lectura.";
        if (r.RepeatedPercent is > 5)
            text += $" El {r.RepeatedPercent:F0} % de las lecturas repite datos: subir más la frecuencia no ayudará.";
        if (r.LostPercent is > 0.5) text += $" Se pierde el {r.LostPercent:F1} % de las lecturas: prueba otro puerto USB o baja la frecuencia.";
        if (r.P99Ms > r.MedianMs * 1.8) text += " Las lecturas llegan irregulares: prueba otro puerto USB o cierra programas pesados.";
        PollingText.Text = text;

        try { PollingHistory.Add(_pollingHistory, r); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageText.Text = $"No se pudo guardar la medición: {ex.Message}";
        }
        ShowPollingHistory();
    }

    private void ShowPollingHistory()
    {
        PollingTable.Children.Clear();
        if (_pollingHistory.Count == 0) return;

        static string Percent(double? v) => v is { } p ? $"{p:F1} %" : "sin dato";
        AddRow(PollingTable, true, "Fecha", "Frecuencia", "Intervalo", "Peor 1 %", "Máximo", "Repetidas", "Perdidas");
        foreach (PollingResult r in _pollingHistory.AsEnumerable().Reverse().Take(PollingRowsShown))
            AddRow(PollingTable, false, $"{r.Date:dd/MM HH:mm}", $"{r.Hz:F0} Hz", $"{r.MedianMs:F2} ms", $"{r.P99Ms:F2} ms",
                $"{r.MaxMs:F2} ms", Percent(r.RepeatedPercent), Percent(r.LostPercent));
    }
}
