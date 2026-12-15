# GestosMano · Detección corporal (gestos) en .NET MAUI

Ejercicio 3 de la píldora *Interfaz Natural de Usuario* (Desarrollo de Interfaces · UD2).

## Qué hace la app

El usuario hace una **foto a su mano** (o la elige de la galería). La app la analiza con
**MediaPipe Gesture Recognizer**, dibuja el esqueleto de la mano en la **zona de captura** y
**resalta en una cuadrícula 2×2** cuál de estos 4 gestos ha detectado, con su **confianza real**:

| Gesto | Nombre en MediaPipe | Acción que ejecuta |
|---|---|---|
| ✋ Mano abierta | `Open_Palm` | Saluda («¡Hola! 👋») |
| ✊ Puño cerrado | `Closed_Fist` | Reinicia los contadores y el fondo |
| 👍 Pulgar arriba | `Thumb_Up` | Suma un «me gusta» |
| ✌️ Victoria | `Victory` | Cambia el fondo a un color pastel aleatorio |

Cada celda cuenta cuántas veces se ha detectado su gesto. Si MediaPipe detecta otro gesto que conoce pero
que no está en la cuadrícula (`Pointing_Up`, `Thumb_Down`, `ILoveYou`) o `None`, se avisa sin resaltar nada.

| Captura en móvil real |
|---|
| <img width="1080" height="2460" alt="1000214651" src="https://github.com/user-attachments/assets/54ed5a3b-5ca5-4792-88ef-e4cb5bd4c6cb" />

|

> Haced la captura en vuestro móvil y guardadla como `docs/captura.jpg`.

## API elegida y por qué

Hemos elegido **detección real con la cámara** en lugar de simularla con gestos táctiles,
porque así la confianza que se muestra es la **real del modelo** y no un número inventado.

| API | Para qué | Por qué |
|---|---|---|
| `MediaPicker` (MAUI Essentials) | Hacer la foto o elegirla de la galería | Ya viene con MAUI. En .NET 10 `MediaPickerOptions` permite **reducir** la foto (640 px) y **girarla** según la orientación real (`RotateImage`). |
| `HybridWebView` (MAUI 10) | Ejecutar JavaScript desde C# y recibir el resultado | MediaPipe para web es JavaScript. Con `InvokeJavaScriptAsync` llamamos a una función JS y recibimos un objeto C#. |
| **MediaPipe Gesture Recognizer** (`@mediapipe/tasks-vision` 1.2.0) | Reconocer el gesto | Gratis, **sin API key**, reconoce 7 gestos y devuelve una **puntuación (score)** de 0 a 1. Se ejecuta en el móvil: la foto **no se envía a ningún servidor**. |
| `GestureRecognizers` (Tap, Swipe, Pinch, Pan) | *Descartada* | Solo simula; la «confianza» no sería real. |

**Necesita internet la primera vez** que se abre la página: el JavaScript de MediaPipe y el modelo
(`gesture_recognizer.task`, ~8 MB) se descargan de jsDelivr y Google Storage.

### Cómo viaja la información

```
[Botón] → MediaPicker (foto 640px) → base64 "data:image/jpeg;base64,..."
   → VisorGestos.InvokeJavaScriptAsync("reconocerGesto", ...)        (C# → JS)
   → MediaPipe recognize(imagen) → { manoDetectada, gesto, confianza, mano }
   → se convierte a ResultadoGesto con GestosJsonContext              (JS → C#)
   → MostrarResultado(): resalta celda, confianza, ejecuta la acción
```

Cuando el modelo termina de cargar, el JavaScript avisa con `window.HybridWebView.SendRawMessage("modelo-listo")`
y C# lo recibe en el evento `RawMessageReceived`; hasta entonces los botones están desactivados.

## Permisos y dónde se declaran

| Plataforma | Archivo | Permiso |
|---|---|---|
| Android | `Platforms/Android/AndroidManifest.xml` | `CAMERA`, `INTERNET` (descargar el modelo), `READ_EXTERNAL_STORAGE` solo hasta Android 12 (galería) y `<queries>` con `IMAGE_CAPTURE` (en Android 11+ hace falta para encontrar la app de cámara). |
| iOS | `Platforms/iOS/Info.plist` | `NSCameraUsageDescription` y `NSPhotoLibraryUsageDescription` |
| Mac Catalyst | `Platforms/MacCatalyst/Info.plist` | Los mismos que iOS |

En tiempo de ejecución el permiso de cámara se pide con la clase **`Permissions`**:
`await Permissions.RequestAsync<Permissions.Camera>()`.

## Elementos XAML y su función (`MainPage.xaml`)

| Elemento | `x:Name` | Función |
|---|---|---|
| `ContentPage` | `Pagina` | La página. Su `BackgroundColor` cambia con el gesto ✌️. |
| `Style` (en `Resources`) | `EstiloCelda` | Estilo común de las 4 celdas. |
| `Label` | `LblEstado` | Estado del modelo (cargando / listo / error). |
| `HybridWebView` | `VisorGestos` | **Zona de captura.** Carga `wwwroot/index.html`, ejecuta MediaPipe y dibuja la foto con el esqueleto de la mano. |
| `Button` | `BtnFoto` | Abre la cámara. |
| `Button` | `BtnGaleria` | Abre la galería. |
| `Label` | `LblGesto` | Nombre del gesto detectado. |
| `Label` | `LblConfianza` | Confianza en % y qué mano es. |
| `ProgressBar` | `BarraConfianza` | La confianza en forma de barra. |
| `Grid` 2×2 | — | La cuadrícula con los 4 gestos. |
| `Border` | `CeldaPalma`, `CeldaPuno`, `CeldaPulgar`, `CeldaVictoria` | Cada celda. Se resalta en verde cuando se detecta su gesto. |
| `Label` | `LblCuentaPalma`, `LblCuentaPuno`, ... | Veces que se ha detectado cada gesto. |
| `Label` | `LblAccion` | Acción que se ha ejecutado. |
| `Label` | `LblMeGusta` | Contador de «me gusta». |

Archivos web (`Resources/Raw/wwwroot/`):

- `index.html`: carga el puente `_framework/hybridwebview.js` de MAUI y nuestro `app.js`.
- `app.js`: carga MediaPipe, define `window.reconocerGesto(dataUrl)` y dibuja el resultado en un `<canvas>`.

## Variables y objetos del code-behind (`MainPage.xaml.cs`)

| Miembro | Tipo | Para qué sirve |
|---|---|---|
| `ConfianzaMinima` | `const double` | 0,5. Por debajo se muestra «(poco seguro)». |
| `colorNormal`, `colorResaltado` | `Color` | Colores de celda normal y resaltada. |
| `gestos` | `Dictionary<string, (string, Border, Label)>` | Nombre de MediaPipe → nombre en español, su celda y su contador. |
| `contadores` | `Dictionary<string, int>` | Cuántas veces se ha detectado cada gesto. |
| `meGusta` | `int` | Contador de la acción 👍. |
| `modeloListo` | `bool` | Evita analizar fotos antes de que MediaPipe haya cargado. |
| `OpcionesFoto()` | método | Crea las `MediaPickerOptions` (640 px, calidad 80, girar foto). |
| `AnalizarFoto()` | método | Pasa la foto a base64 y llama a `reconocerGesto` en JavaScript. |
| `MostrarResultado()` | método | Resalta la celda, muestra la confianza y llama a la acción. |
| `EjecutarAccion()` | método | La acción de cada gesto. |
| `AnimarCelda()` | método | Pequeña animación de escala (`ScaleToAsync`). |
| `ResultadoGesto` | clase | Lo que devuelve el JavaScript (`ManoDetectada`, `Gesto`, `Confianza`, `Mano`). |
| `GestosJsonContext` | `JsonSerializerContext` | Le dice a `InvokeJavaScriptAsync` cómo convertir el JSON a `ResultadoGesto` (obligatorio en MAUI). |

## Eventos y sus manejadores

| Evento | Manejador | Qué hace |
|---|---|---|
| `HybridWebView.RawMessageReceived` | `OnMensajeWeb` | Recibe `modelo-listo` (activa los botones) o `error:...`. |
| `BtnFoto.Clicked` | `OnHacerFotoClicked` | Pide permiso de cámara y llama a `MediaPicker.CapturePhotoAsync`. |
| `BtnGaleria.Clicked` | `OnGaleriaClicked` | Llama a `MediaPicker.PickPhotosAsync`. |

`RawMessageReceived` puede llegar desde otro hilo, por eso la interfaz se actualiza dentro de
`MainThread.BeginInvokeOnMainThread(...)`.

## Cómo ejecutarla

1. Móvil Android con **depuración USB** y **conexión a internet** (el emulador no tiene cámara real).
2. Abrir `GestosMano.csproj` en Visual Studio 2026, elegir el móvil y pulsar ▶.
3. O por consola: `dotnet build -t:Run -f net10.0-android`
4. Para depurar el JavaScript: con el móvil conectado, abrir `chrome://inspect` en Chrome del PC
   (está activado con `AddHybridWebViewDeveloperTools()` en `MauiProgram.cs`, solo en Debug).

> ⚠️ **La ruta del proyecto no puede tener tildes ni «ñ»** (por ejemplo `C:\Users\Rubén\...`).
> La herramienta `aapt2` de Android falla con el error `APT2265`. Usad una carpeta como `C:\DAM\GestosMano`.

### Probado

El código de MediaPipe (`app.js`) se ha probado con las fotos de ejemplo de MediaPipe:
👍 `Thumb_Up` 74,6 % · ✌️ `Victory` 78,3 % · ✊ `Closed_Fist` 90,1 % · ☝️ `Pointing_Up` 83,0 % (no está en la cuadrícula).
