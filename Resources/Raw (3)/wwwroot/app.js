// Reconocimiento de gestos de la mano con MediaPipe (se ejecuta dentro del HybridWebView).
// La foto NO sale del móvil: el modelo se descarga una vez y se ejecuta en local.
import {
    GestureRecognizer,
    FilesetResolver,
    DrawingUtils
} from "https://cdn.jsdelivr.net/npm/@mediapipe/tasks-vision@1.2.0/vision_bundle.mjs";

const WASM = "https://cdn.jsdelivr.net/npm/@mediapipe/tasks-vision@1.2.0/wasm";
const MODELO = "https://storage.googleapis.com/mediapipe-models/gesture_recognizer/gesture_recognizer/float16/1/gesture_recognizer.task";

const lienzo = document.getElementById("lienzo");
const ctx = lienzo.getContext("2d");
const mensaje = document.getElementById("mensaje");

let reconocedor = null;

// Avisa a C# (llega al evento RawMessageReceived)
function avisarDotNet(texto) {
    window.HybridWebView.SendRawMessage(texto);
}

// 1. Cargar el modelo al abrir la página
async function cargarModelo() {
    try {
        const vision = await FilesetResolver.forVisionTasks(WASM);
        reconocedor = await GestureRecognizer.createFromOptions(vision, {
            baseOptions: { modelAssetPath: MODELO, delegate: "CPU" },
            runningMode: "IMAGE",   // analizamos fotos sueltas, no vídeo
            numHands: 1
        });
        mensaje.textContent = "Listo. Haz una foto a tu mano ✋";
        avisarDotNet("modelo-listo");
    } catch (e) {
        mensaje.textContent = "No se pudo cargar el modelo. ¿Hay conexión a internet?";
        avisarDotNet("error:No se pudo cargar el modelo (" + e + ")");
    }
}

// 2. Función que llama C# con InvokeJavaScriptAsync("reconocerGesto", ...)
//    Recibe la foto como data URL y devuelve el gesto con su confianza.
window.reconocerGesto = async function (dataUrl) {
    const imagen = new Image();
    imagen.src = dataUrl;
    await imagen.decode();

    const resultado = reconocedor.recognize(imagen);

    dibujar(imagen, resultado);

    // Sin manos en la foto
    if (!resultado.gestures || resultado.gestures.length === 0) {
        return { manoDetectada: false, gesto: "", confianza: 0, mano: "" };
    }

    // El primer gesto de la primera mano es el más probable
    const mejor = resultado.gestures[0][0];
    const mano = resultado.handedness[0][0];

    return {
        manoDetectada: true,
        gesto: mejor.categoryName,   // "Open_Palm", "Closed_Fist", "Thumb_Up", "Victory", "None"...
        confianza: mejor.score,      // confianza real del modelo, entre 0 y 1
        mano: mano.categoryName      // "Left" o "Right"
    };
};

// Dibuja la foto y encima el esqueleto de la mano (21 puntos)
function dibujar(imagen, resultado) {
    lienzo.width = imagen.naturalWidth;
    lienzo.height = imagen.naturalHeight;
    ctx.drawImage(imagen, 0, 0);

    const dibujo = new DrawingUtils(ctx);
    for (const puntos of resultado.landmarks) {
        dibujo.drawConnectors(puntos, GestureRecognizer.HAND_CONNECTIONS, { color: "#00E676", lineWidth: 4 });
        dibujo.drawLandmarks(puntos, { color: "#FF1744", radius: 4 });
    }

    lienzo.style.display = "block";
    mensaje.style.display = "none";
}

cargarModelo();
