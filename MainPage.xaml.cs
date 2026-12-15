using System.Text.Json.Serialization;

namespace GestosMano;

public partial class MainPage : ContentPage
{
    // Por debajo de esta confianza avisamos de que el modelo no está seguro
    private const double ConfianzaMinima = 0.5;

    // Colores de las celdas de la cuadrícula
    private readonly Color colorNormal = Color.FromArgb("#EEEEEE");
    private readonly Color colorResaltado = Color.FromArgb("#A5D6A7");

    // Los 4 gestos: nombre que devuelve MediaPipe -> datos para la UI
    private readonly Dictionary<string, (string Nombre, Border Celda, Label Cuenta)> gestos;

    // Cuántas veces se ha detectado cada gesto
    private readonly Dictionary<string, int> contadores = new();

    // true cuando MediaPipe ha terminado de cargar el modelo
    private bool modeloListo;

    // Contador de "me gusta" (sube con el pulgar arriba)
    private int meGusta;

    public MainPage()
    {
        InitializeComponent();

        gestos = new()
        {
            ["Open_Palm"]   = ("Mano abierta ✋", CeldaPalma, LblCuentaPalma),
            ["ILoveYou"] = ("Te Quiero 🤟", CeldaPuno, LblCuentaPuno),
            ["Thumb_Up"]    = ("Pulgar arriba 👍", CeldaPulgar, LblCuentaPulgar),
            ["Victory"]     = ("Victoria ✌️", CeldaVictoria, LblCuentaVictoria),
        };

        foreach (var clave in gestos.Keys)
            contadores[clave] = 0;
    }

    // Mensajes que el JavaScript nos envía con window.HybridWebView.SendRawMessage(...)
    private void OnMensajeWeb(object? sender, HybridWebViewRawMessageReceivedEventArgs e)
    {
        string mensaje = e.Message ?? "";

        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (mensaje == "modelo-listo")
            {
                modeloListo = true;
                LblEstado.Text = "✅ Modelo cargado. Haz una foto a tu mano.";
                BtnFoto.IsEnabled = MediaPicker.Default.IsCaptureSupported;
                BtnGaleria.IsEnabled = true;
            }
            else if (mensaje.StartsWith("error:"))
            {
                LblEstado.Text = "❌ " + mensaje["error:".Length..];
            }
        });
    }

    // Botón "Hacer foto": abre la cámara
    private async void OnHacerFotoClicked(object? sender, EventArgs e)
    {
        // Pedimos el permiso de cámara con la clase Permissions
        var estado = await Permissions.RequestAsync<Permissions.Camera>();
        if (estado != PermissionStatus.Granted)
        {
            await DisplayAlertAsync("Permiso denegado", "Necesito la cámara para ver tu mano.", "OK");
            return;
        }

        FileResult? foto = await MediaPicker.Default.CapturePhotoAsync(OpcionesFoto());
        await AnalizarFoto(foto);
    }

    // Botón "Galería": elige una foto ya hecha
    private async void OnGaleriaClicked(object? sender, EventArgs e)
    {
        var fotos = await MediaPicker.Default.PickPhotosAsync(OpcionesFoto());
        await AnalizarFoto(fotos?.FirstOrDefault());
    }

    // Reducimos la foto para que viaje rápido al JavaScript y la giramos según la orientación real
    private static MediaPickerOptions OpcionesFoto() => new()
    {
        Title = "Foto de tu mano",
        MaximumWidth = 640,
        MaximumHeight = 640,
        CompressionQuality = 80,
        RotateImage = true,
        SelectionLimit = 1
    };

    // Envía la foto a MediaPipe y muestra el resultado
    private async Task AnalizarFoto(FileResult? foto)
    {
        if (foto is null || !modeloListo)
            return;

        LblGesto.Text = "🔍 Analizando...";

        // 1. Convertimos la foto a "data URL" (texto base64) para pasársela al JavaScript
        await using var flujo = await foto.OpenReadAsync();
        using var memoria = new MemoryStream();
        await flujo.CopyToAsync(memoria);
        string tipo = string.IsNullOrEmpty(foto.ContentType) ? "image/jpeg" : foto.ContentType;
        string dataUrl = $"data:{tipo};base64,{Convert.ToBase64String(memoria.ToArray())}";

        try
        {
            // 2. Llamamos a la función JavaScript reconocerGesto(dataUrl) y esperamos su resultado
            ResultadoGesto? resultado = await VisorGestos.InvokeJavaScriptAsync(
                "reconocerGesto",
                GestosJsonContext.Default.ResultadoGesto,
                [dataUrl],
                [GestosJsonContext.Default.String]);

            // 3. Actualizamos la interfaz
            MostrarResultado(resultado);
        }
        catch (Exception ex)
        {
            LblGesto.Text = "Error al analizar la foto";
            LblEstado.Text = "❌ " + ex.Message;
        }
    }

    private void MostrarResultado(ResultadoGesto? r)
    {
        // Quitamos el resaltado de todas las celdas
        foreach (var g in gestos.Values)
            g.Celda.BackgroundColor = colorNormal;

        if (r is null || !r.ManoDetectada)
        {
            LblGesto.Text = "No veo ninguna mano 🤷";
            LblConfianza.Text = "Confianza: -";
            BarraConfianza.Progress = 0;
            return;
        }

        // Confianza REAL que devuelve el modelo (score entre 0 y 1)
        LblConfianza.Text = $"Confianza: {r.Confianza:P1}" +
                            (r.Confianza < ConfianzaMinima ? " (poco seguro)" : "") +
                            $" · mano {(r.Mano == "Left" ? "izquierda" : "derecha")}";
        BarraConfianza.Progress = r.Confianza;

        if (!gestos.TryGetValue(r.Gesto, out var gesto))
        {
            // MediaPipe conoce más gestos (Pointing_Up, Thumb_Down, ILoveYou...) pero aquí solo usamos 4
            LblGesto.Text = r.Gesto == "None"
                ? "Mano detectada, pero no es ningún gesto"
                : $"Gesto «{r.Gesto}» no está en la cuadrícula";
            return;
        }

        // Resaltamos la celda del gesto detectado con una pequeña animación
        LblGesto.Text = gesto.Nombre;
        gesto.Celda.BackgroundColor = colorResaltado;
        _ = AnimarCelda(gesto.Celda);

        contadores[r.Gesto]++;
        gesto.Cuenta.Text = $"{contadores[r.Gesto]} veces";

        EjecutarAccion(r.Gesto);
    }

    // Cada gesto ejecuta una acción distinta
    private void EjecutarAccion(string gesto)
    {
        switch (gesto)
        {
            case "Open_Palm":
                LblAccion.Text = "Acción: ¡Hola! 👋";
                Pagina.BackgroundColor = Color.FromRgb(135, 206, 235);
                break;

            case "ILoveYou":
                // El móvil dice "Te quiero" en voz alta
                LblAccion.Text = "Acción: 🔊 «Te quiero»";
                _ = DecirEnVozAlta("Te quiero");
                break;

            case "Thumb_Up":
                // Suma un "me gusta" al marcador
                meGusta++;
                LblMeGusta.Text = $"👍 Me gusta: {meGusta}";
                LblAccion.Text = "Acción: +1 me gusta";
                Pagina.BackgroundColor = Color.FromRgb(144, 238, 144);
                break;

            case "Victory":
                // Pone un color de fondo distinto cada vez (claro, para que se lea el texto)
                Pagina.BackgroundColor = Color.FromRgb(
                    Random.Shared.Next(150, 256),
                    Random.Shared.Next(150, 256),
                    Random.Shared.Next(150, 256));
                LblAccion.Text = "Acción: color aleatorio 🎨";
                break;
        }
    }

    // Lee un texto en voz alta con la voz del sistema (TextToSpeech de MAUI)
    private async Task DecirEnVozAlta(string texto)
    {
        try
        {
            await TextToSpeech.Default.SpeakAsync(texto);
        }
        catch (Exception ex)
        {
            LblEstado.Text = "❌ No se pudo hablar: " + ex.Message;
        }
    }

    private static async Task AnimarCelda(Border celda)
    {
        await celda.ScaleToAsync(1.1, 120);
        await celda.ScaleToAsync(1.0, 120);
    }
}

// Lo que devuelve la función JavaScript reconocerGesto()
public class ResultadoGesto
{
    public bool ManoDetectada { get; set; }
    public string Gesto { get; set; } = "";
    public double Confianza { get; set; }
    public string Mano { get; set; } = "";
}

// Necesario para que HybridWebView convierta el JSON del JavaScript a objetos C#
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(ResultadoGesto))]
[JsonSerializable(typeof(string))]
internal partial class GestosJsonContext : JsonSerializerContext
{
}
