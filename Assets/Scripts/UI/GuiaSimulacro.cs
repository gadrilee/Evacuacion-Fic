using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

// Guía del happy path: decide el siguiente paso recomendado, lo explica en el panel
// "SIGUIENTE PASO", gira la flecha del HUD hacia la siguiente esquina de la ruta (NavMesh,
// así respeta muros y escaleras) y coloca una baliza flotante sobre el objetivo.
public class GuiaSimulacro : MonoBehaviour
{
    public enum Tipo { Atrapado, Mision, Extintor, Cancha }

    public struct Objetivo
    {
        public Vector3 posicion;
        public string nombre;
        public Tipo tipo;
        public int puntos;
        public bool destacado;   // Decano Miguel Peinado
        public string ubicacion;
    }

    public static GuiaSimulacro Instancia { get; private set; }

    [SerializeField] Transform jugador;
    [SerializeField] Transform camara;
    [SerializeField] Transform puntoEncuentro;
    [SerializeField] TMP_Text textoPaso;
    [SerializeField] TMP_Text textoDetalle;
    [SerializeField] RectTransform flecha;
    [SerializeField] float intervalo = 0.25f;

    public readonly List<Objetivo> Objetivos = new List<Objetivo>();
    public bool HayActual { get; private set; }
    public Objetivo Actual { get; private set; }
    public Vector3 SiguienteEsquina { get; private set; }

    PersonaAtrapada[] atrapados;
    PulsadorAlarma pulsador;
    PuertaCortahumo puerta;
    VerificadorAula verificador;
    Extintor[] extintores;
    NavMeshPath ruta;
    float proximo;
    float distancia;
    TextMeshPro baliza;

    public static int Piso(float y) => Mathf.Clamp(Mathf.RoundToInt((y - 0.35f) / 3.3f), 0, 4);
    public static string NombrePiso(int p) => p == 0 ? "Planta Baja" : "Piso " + p;
    public static string Corto(int p) => p == 0 ? "PB" : "P" + p;
    public static bool EnEdificio(Vector3 p) => p.x > -0.5f && p.x < 24.5f && p.z > -0.5f && p.z < 66.5f;

    void Awake()
    {
        Instancia = this;
        ruta = new NavMeshPath();
    }

    void OnDestroy() { if (Instancia == this) Instancia = null; }

    void Start()
    {
        atrapados = FindObjectsByType<PersonaAtrapada>();
        pulsador = FindAnyObjectByType<PulsadorAlarma>();
        puerta = FindAnyObjectByType<PuertaCortahumo>();
        verificador = FindAnyObjectByType<VerificadorAula>();
        extintores = FindObjectsByType<Extintor>();
        if (textoDetalle != null && !textoDetalle.enableAutoSizing)
        {
            // El detalle puede tener 3 líneas (ruta + seguidores + extintor): se ajusta al panel.
            textoDetalle.fontSizeMax = textoDetalle.fontSize; textoDetalle.fontSizeMin = 12f; textoDetalle.enableAutoSizing = true;
        }
        var go = new GameObject("Baliza_Objetivo");
        baliza = go.AddComponent<TextMeshPro>();
        baliza.alignment = TextAlignmentOptions.Center;
        baliza.fontSize = 6f;
        baliza.color = new Color(1f, 0.85f, 0.1f);
        baliza.outlineWidth = 0.25f;
        baliza.outlineColor = Color.black;
        baliza.rectTransform.sizeDelta = new Vector2(6f, 2f);
        Recalcular();
    }

    void Update()
    {
        if (Time.time >= proximo) { proximo = Time.time + intervalo; Recalcular(); }
        Vector3 cam = camara != null ? camara.position : jugador.position;
        if (flecha != null)
        {
            flecha.gameObject.SetActive(HayActual);
            if (HayActual)
            {
                Vector3 dir = SiguienteEsquina - jugador.position; dir.y = 0f;
                Vector3 fwd = camara != null ? camara.forward : jugador.forward; fwd.y = 0f;
                float ang = dir.sqrMagnitude > 0.01f ? Vector3.SignedAngle(fwd, dir, Vector3.up) : 0f;
                flecha.localRotation = Quaternion.Euler(0f, 0f, -ang);
            }
        }
        if (baliza != null)
        {
            baliza.gameObject.SetActive(HayActual);
            if (HayActual)
            {
                baliza.transform.position = Actual.posicion + Vector3.up * (2.6f + Mathf.Sin(Time.time * 3f) * 0.15f);
                Vector3 mira = baliza.transform.position - cam;
                if (mira.sqrMagnitude > 0.01f) baliza.transform.rotation = Quaternion.LookRotation(mira);
                float d = Vector3.Distance(cam, baliza.transform.position);
                baliza.transform.localScale = Vector3.one * Mathf.Clamp(d / 12f, 0.35f, 2.5f);
            }
        }
    }

    void Recalcular()
    {
        Objetivos.Clear();
        GestorSimulacro g = GestorSimulacro.Instancia;
        if (jugador == null) return;
        if (atrapados != null)
            foreach (var a in atrapados)
                if (a != null && a.PuedeInteractuar) Objetivos.Add(new Objetivo { posicion = a.transform.position, nombre = a.NombrePersona, tipo = Tipo.Atrapado,
                    puntos = a.Puntos, destacado = a.Tipo == TipoPersonaje.Decano, ubicacion = a.Ubicacion });
        if (pulsador != null && pulsador.PuedeInteractuar) Objetivos.Add(new Objetivo { posicion = pulsador.transform.position, nombre = "Pulsador de alarma", tipo = Tipo.Mision });
        if (verificador != null && verificador.PuedeInteractuar) Objetivos.Add(new Objetivo { posicion = verificador.transform.position, nombre = "Verificar Aula 236-12", tipo = Tipo.Mision });
        if (puerta != null && puerta.PuedeInteractuar) Objetivos.Add(new Objetivo { posicion = puerta.transform.position + new Vector3(0f, 0f, 0.8f), nombre = "Puerta cortahumo", tipo = Tipo.Mision });
        if (extintores != null)
            foreach (var e in extintores)
                if (e != null && e.Disponible) Objetivos.Add(new Objetivo { posicion = e.transform.position, nombre = "Extintor", tipo = Tipo.Extintor });
        if (puntoEncuentro != null) Objetivos.Add(new Objetivo { posicion = puntoEncuentro.position, nombre = "Punto de encuentro (cancha)", tipo = Tipo.Cancha });

        HayActual = false;
        if (g == null || g.Terminado) { Escribir("", ""); return; }

        int paso; string titulo;
        Objetivo? elegido = null;
        if (pulsador != null && pulsador.PuedeInteractuar && (g.Estado == EstadoSimulacro.Normal || g.MisionesExtraCompletadas < g.MisionesExtraObjetivo))
        {
            elegido = Buscar(Tipo.Mision, "Pulsador");
            paso = 1; titulo = g.Estado == EstadoSimulacro.Normal ? "Activa el PULSADOR DE ALARMA con [E]" : "Confirma la alarma en el PULSADOR con [E]";
        }
        else if (Objetivos.Exists(o => o.tipo == Tipo.Atrapado))
        {
            elegido = MasCercano(Tipo.Atrapado);
            var ob = elegido.Value;
            paso = 2;
            titulo = ob.destacado
                ? "<color=#FFD700>Rescatar al " + Primero(ob.nombre) + " (+" + ob.puntos + " pts)" + (string.IsNullOrEmpty(ob.ubicacion) ? "" : " — " + ob.ubicacion) + "</color> [E]"
                : "Rescata a " + Primero(ob.nombre) + " (+" + ob.puntos + " pts) con [E]  (" + g.PersonasRescatadas + "/" + g.PersonasAtrapadasTotales + ", mín. " + g.PersonasAtrapadasObjetivo + ")";
        }
        else if (g.MisionesExtraCompletadas < g.MisionesExtraObjetivo && Objetivos.Exists(o => o.tipo == Tipo.Mision))
        {
            elegido = MasCercano(Tipo.Mision);
            paso = 3; titulo = "Misión extra: " + elegido.Value.nombre + " con [E]";
        }
        else
        {
            elegido = Buscar(Tipo.Cancha, "");
            paso = 4; titulo = g.Estado == EstadoSimulacro.Normal ? "Espera la alarma o actívala" : "¡Sal a la CANCHA (punto de encuentro)!";
        }
        if (g.EsperandoDecision)
        {
            titulo = "En la cancha: [T] terminar (PUNTAJE " + g.PuntajeTotal + ") o vuelve por más atrapados";
        }
        if (elegido == null) { Escribir("", ""); return; }
        Actual = elegido.Value; HayActual = true;
        CalcularRuta(Actual.posicion);

        int pisoJ = EnEdificio(jugador.position) ? Piso(jugador.position.y) : -1;
        int pisoO = EnEdificio(Actual.posicion) ? Piso(Actual.posicion.y) : -1;
        string detalle;
        if (pisoJ >= 0 && pisoO >= 0 && pisoJ != pisoO)
            detalle = (pisoO > pisoJ ? "<color=#7FD8FF>▲ Sube al " : "<color=#7FD8FF>▼ Baja a ") + NombrePiso(pisoO) + " por las ESCALERAS</color>";
        else if (pisoJ > 0 && pisoO < 0)
            detalle = "<color=#7FD8FF>▼ Baja a Planta Baja por las ESCALERAS y sal por el puente o la salida lateral</color>";
        else
            detalle = "Sigue la flecha" + (pisoO >= 0 ? " · " + NombrePiso(pisoO) : " · Exterior");
        detalle += "  ·  <b>" + Mathf.RoundToInt(distancia) + " m</b>";
        // Extintor más cercano cuando hace falta (sin extintor en la mano o con poca carga).
        Extintor enMano = Extintor.EnMano;
        if (g.Estado == EstadoSimulacro.Emergencia && (enMano == null || enMano.CargaNormalizada < 0.25f))
        {
            Objetivo? ext = MasCercano(Tipo.Extintor);
            if (ext != null)
            {
                int pe = EnEdificio(ext.Value.posicion) ? Piso(ext.Value.posicion.y) : -1;
                detalle += "\n<size=85%><color=#FF6B6B>" + (enMano == null ? "Extintor más cercano" : "Extintor casi vacío: cámbialo con [E] en el más cercano")
                    + ": " + (pe >= 0 ? NombrePiso(pe) : "exterior") + " (" + Mathf.RoundToInt(Vector3.Distance(jugador.position, ext.Value.posicion)) + " m, punto rojo en el mapa)</color></size>";
            }
        }
        if (g.SeguidoresActivos > 0) detalle += "\n<color=#FFB347>" + g.SeguidoresActivos + " persona(s) te siguen: avanza sin alejarte demasiado.</color>";
        else if (paso == 1 && g.Estado == EstadoSimulacro.Normal) detalle += "\n<size=85%>La alarma sonará sola en " + Mathf.CeilToInt(g.SegundosParaAlarma) + " s si no la activas.</size>";
        Escribir("<color=#FFD54A>PASO " + paso + "/4</color>  " + titulo, detalle);
        if (baliza != null)
            baliza.text = Actual.tipo == Tipo.Atrapado
                ? "▼\n<size=60%>" + (Actual.destacado ? "<color=#FFD700>" : "") + Primero(Actual.nombre) + " (+" + Actual.puntos + " pts)" + (Actual.destacado ? "</color>" : "") + "</size>"
                : "▼\n<size=60%>" + Actual.nombre + "</size>";
    }

    static string Primero(string nombre)
    {
        int i = nombre.IndexOf(" (");
        return i > 0 ? nombre.Substring(0, i) : nombre;
    }

    Objetivo? Buscar(Tipo t, string contiene)
    {
        foreach (var o in Objetivos) if (o.tipo == t && o.nombre.Contains(contiene)) return o;
        return null;
    }

    Objetivo? MasCercano(Tipo t)
    {
        Objetivo? mejor = null; float md = float.MaxValue;
        int pj = Piso(jugador.position.y);
        foreach (var o in Objetivos)
        {
            if (o.tipo != t) continue;
            float d = Vector3.Distance(jugador.position, o.posicion) + Mathf.Abs(Piso(o.posicion.y) - pj) * 25f;
            if (o.destacado) d -= 15f;   // el Decano Miguel Peinado vale más: se recomienda primero si está razonablemente cerca
            if (d < md) { md = d; mejor = o; }
        }
        return mejor;
    }

    void CalcularRuta(Vector3 destino)
    {
        SiguienteEsquina = destino;
        distancia = Vector3.Distance(jugador.position, destino);
        if (!NavMesh.SamplePosition(jugador.position, out NavMeshHit a, 2f, NavMesh.AllAreas)) return;
        if (!NavMesh.SamplePosition(destino, out NavMeshHit b, 3f, NavMesh.AllAreas)) return;
        if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, ruta) || ruta.corners.Length < 2) return;
        var c = ruta.corners;
        float total = 0f;
        for (int i = 1; i < c.Length; i++) total += Vector3.Distance(c[i - 1], c[i]);
        distancia = total;
        for (int i = 1; i < c.Length; i++)
        {
            Vector3 d = c[i] - jugador.position; d.y = 0f;
            if (d.magnitude > 1.2f || i == c.Length - 1) { SiguienteEsquina = c[i]; break; }
        }
    }

    void Escribir(string paso, string detalle)
    {
        if (textoPaso != null) textoPaso.text = paso;
        if (textoDetalle != null) textoDetalle.text = detalle;
    }
}
