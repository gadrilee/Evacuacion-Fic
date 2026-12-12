using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Minimapa 2D del Módulo 236 en la esquina superior derecha: planta del edificio, escaleras,
// ascensor, puente y cancha; marcadores en tiempo real del jugador (flecha que rota),
// atrapados, misiones extra, extintor y punto de encuentro. Los objetivos de otro piso
// muestran ▲/▼ y el piso; el objetivo recomendado por la guía pulsa.
public class MinimapaSimulacro : MonoBehaviour
{
    [SerializeField] RectTransform areaMapa;
    [SerializeField] TMP_Text titulo;
    [SerializeField] Transform jugador;
    [SerializeField] Sprite spritePunto;

    const float XMin = -6f, XMax = 68f, ZMin = -14f, ZMax = 70f;
    static readonly Color CAtrapado = new Color(1f, 0.6f, 0.1f), CMision = new Color(0.35f, 0.85f, 1f),
        CExtintor = new Color(1f, 0.2f, 0.2f), CCancha = new Color(0.3f, 1f, 0.4f), CDecano = new Color(1f, 0.84f, 0f);

    RectTransform flechaJugador;
    readonly List<Image> puntos = new List<Image>();
    readonly List<TMP_Text> etiquetas = new List<TMP_Text>();

    void Start()
    {
        LimpiarLeyenda();
        if (areaMapa == null) return;
        Rect(-6f, -12f, 0f, 0f, new Color(0.3f, 0.3f, 0.32f, 0.6f));            // parqueo/vereda
        Rect(30f, 6f, 66f, 60f, new Color(0.15f, 0.55f, 0.2f, 0.75f));            // cancha
        Rect(10f, -10f, 14f, 0f, new Color(0.8f, 0.7f, 0.5f, 0.9f));              // puentecito
        Rect(24f, 31f, 31f, 37f, new Color(0.8f, 0.8f, 0.78f, 0.7f));             // caminera salida lateral
        Rect(0f, 0f, 24f, 66f, new Color(0.22f, 0.25f, 0.32f, 0.95f));            // edificio
        Rect(0f, 24f, 10f, 58f, new Color(0.3f, 0.34f, 0.44f, 1f));               // aulas oeste
        Rect(14f, 24f, 24f, 58f, new Color(0.3f, 0.34f, 0.44f, 1f));              // aulas este
        Rect(10f, 12f, 24f, 66f, new Color(0.62f, 0.64f, 0.68f, 1f));             // hall + pasillo
        Rect(14f, 24f, 24f, 58f, new Color(0.3f, 0.34f, 0.44f, 1f));
        Rect(0f, 58f, 10f, 66f, new Color(0.25f, 0.4f, 0.6f, 1f));                // baño H
        Rect(14f, 58f, 24f, 66f, new Color(0.6f, 0.3f, 0.45f, 1f));               // baño M
        Rect(0f, 12f, 10f, 24f, new Color(0.95f, 0.95f, 0.95f, 1f));              // escaleras
        Rect(21.8f, 15f, 24f, 19f, new Color(0.2f, 0.45f, 0.95f, 1f));            // ascensor
        Etiqueta(new Vector3(5f, 0f, 18f), "ESC", 13f, new Color(0.1f, 0.1f, 0.1f));
        Etiqueta(new Vector3(48f, 0f, 33f), "CANCHA", 14f, Color.white);
        Etiqueta(new Vector3(17f, 0f, 6f), "FRENTE", 11f, new Color(0.85f, 0.85f, 0.85f));

        var fj = new GameObject("Flecha_Jugador", typeof(RectTransform));
        flechaJugador = fj.GetComponent<RectTransform>();
        flechaJugador.SetParent(areaMapa, false);
        flechaJugador.anchorMin = flechaJugador.anchorMax = Vector2.zero;
        flechaJugador.sizeDelta = new Vector2(18f, 18f);
        CrearFlecha(flechaJugador, new Color(0.3f, 1f, 0.45f), 18f);
    }

    // Flecha hecha con rectángulos (no depende de glifos): cuerpo + dos alas.
    public static void CrearFlecha(RectTransform padre, Color color, float tam)
    {
        Image Parte(Vector2 pos, Vector2 size, float rot)
        {
            var go = new GameObject("Parte", typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(padre, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size; rt.localRotation = Quaternion.Euler(0f, 0f, rot);
            var im = go.AddComponent<Image>(); im.color = color; im.raycastTarget = false;
            return im;
        }
        float w = tam * 0.22f;
        Parte(new Vector2(0f, -tam * 0.1f), new Vector2(w, tam * 0.8f), 0f);
        Parte(new Vector2(-tam * 0.17f, tam * 0.17f), new Vector2(w, tam * 0.55f), -45f);
        Parte(new Vector2(tam * 0.17f, tam * 0.17f), new Vector2(w, tam * 0.55f), 45f);
    }

    Vector2 AMapa(Vector3 p)
    {
        Rect r = areaMapa.rect;
        return new Vector2(Mathf.InverseLerp(XMin, XMax, p.x) * r.width, Mathf.InverseLerp(ZMin, ZMax, p.z) * r.height);
    }

    // La leyenda del mapa está guardada en la escena y usa símbolos (★ ▲ ▼ ●) que la fuente
    // LiberationSans SDF no tiene y se ven como cuadros. Se reemplazan por texto ASCII.
    void LimpiarLeyenda()
    {
        foreach (TMP_Text txt in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (txt.gameObject.name != "Leyenda_Mapa") continue;
            txt.text = txt.text.Replace("★", "*").Replace("▲▼", "^v").Replace("▲", "^").Replace("▼", "v").Replace("●", "o");
        }
    }

    void Rect(float x0, float z0, float x1, float z1, Color c)
    {
        var go = new GameObject("Plano", typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(areaMapa, false);
        rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = Vector2.zero;
        Vector2 a = AMapa(new Vector3(x0, 0f, z0)), b = AMapa(new Vector3(x1, 0f, z1));
        rt.anchoredPosition = a; rt.sizeDelta = b - a;
        var im = go.AddComponent<Image>(); im.color = c; im.raycastTarget = false;
    }

    TMP_Text Etiqueta(Vector3 p, string txt, float tam, Color c)
    {
        var go = new GameObject("Etiqueta", typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(areaMapa, false);
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.anchoredPosition = AMapa(p); rt.sizeDelta = new Vector2(70f, 20f);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = txt; t.fontSize = tam; t.color = c; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
        t.fontStyle = FontStyles.Bold;
        return t;
    }

    void Update()
    {
        if (areaMapa == null || jugador == null) return;
        int pisoJ = GuiaSimulacro.EnEdificio(jugador.position) ? GuiaSimulacro.Piso(jugador.position.y) : -1;
        if (titulo != null) titulo.text = "MAPA — " + (pisoJ < 0 ? "EXTERIOR" : GuiaSimulacro.NombrePiso(pisoJ).ToUpper());
        flechaJugador.anchoredPosition = AMapa(jugador.position);
        flechaJugador.localRotation = Quaternion.Euler(0f, 0f, -jugador.eulerAngles.y);
        flechaJugador.SetAsLastSibling();

        var guia = GuiaSimulacro.Instancia;
        int n = 0;
        if (guia != null)
        {
            foreach (var o in guia.Objetivos)
            {
                Color c = o.destacado ? CDecano : o.tipo == GuiaSimulacro.Tipo.Atrapado ? CAtrapado : o.tipo == GuiaSimulacro.Tipo.Mision ? CMision : o.tipo == GuiaSimulacro.Tipo.Extintor ? CExtintor : CCancha;
                bool actual = guia.HayActual && o.nombre == guia.Actual.nombre && o.posicion == guia.Actual.posicion;
                int pisoO = GuiaSimulacro.EnEdificio(o.posicion) ? GuiaSimulacro.Piso(o.posicion.y) : -1;
                string marca = "";
                if (pisoO >= 0 && pisoO != pisoJ) marca = (pisoJ < 0 || pisoO > pisoJ ? "^" : "v") + GuiaSimulacro.Corto(pisoO);
                if (o.destacado) marca = "*DECANO " + marca;
                Marcador(n++, AMapa(o.posicion), c, actual, marca, o.destacado);
            }
        }
        for (int i = n; i < puntos.Count; i++) { puntos[i].gameObject.SetActive(false); etiquetas[i].gameObject.SetActive(false); }
    }

    void Marcador(int i, Vector2 pos, Color c, bool actual, string marca, bool destacado = false)
    {
        while (puntos.Count <= i)
        {
            var go = new GameObject("Marcador", typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(areaMapa, false);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            var im = go.AddComponent<Image>(); im.sprite = spritePunto; im.raycastTarget = false;
            puntos.Add(im);
            var tg = new GameObject("Piso", typeof(RectTransform));
            var trt = tg.GetComponent<RectTransform>();
            trt.SetParent(areaMapa, false);
            trt.anchorMin = trt.anchorMax = Vector2.zero; trt.sizeDelta = new Vector2(46f, 16f);
            var t = tg.AddComponent<TextMeshProUGUI>(); t.fontSize = 12f; t.fontStyle = FontStyles.Bold; t.alignment = TextAlignmentOptions.Left; t.raycastTarget = false;
            etiquetas.Add(t);
        }
        var p = puntos[i]; var e = etiquetas[i];
        p.gameObject.SetActive(true);
        float s = (actual ? 13f + Mathf.PingPong(Time.time * 14f, 7f) : 10f) + (destacado ? 4f : 0f);
        p.rectTransform.sizeDelta = new Vector2(s, s);
        p.rectTransform.anchoredPosition = pos;
        p.color = actual ? Color.Lerp(c, Color.white, Mathf.PingPong(Time.time * 2f, 0.6f)) : c;
        e.gameObject.SetActive(marca.Length > 0);
        e.text = marca; e.color = c;
        e.rectTransform.sizeDelta = new Vector2(destacado ? 110f : 46f, 16f);
        e.rectTransform.anchoredPosition = pos + new Vector2(destacado ? 60f : 28f, 0f);
    }
}
