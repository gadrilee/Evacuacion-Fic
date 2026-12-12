using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public enum EstadoSimulacro { Normal, Emergencia, Victoria, Derrota }

// Resumen que recibe la pantalla de resultados.
public struct ResultadoSimulacro
{
    public bool exito;
    public string motivo;
    public float tiempoEvacuacion;
    public int rescatadas;
    public int rescatadasObjetivo;
    public int atrapadasTotales;
    public int misionesExtra;
    public int misionesExtraTotales;
    public int misionesExtraObjetivo;
    public int evacuadosNPC;
    public int totalNPC;
    public int guiadas;
    public List<string> misionesCompletadas;
    public int puntaje;
    public int puntajeMaximo;
    public Dictionary<TipoPersonaje, int> rescatadosPorTipo;
    public Dictionary<TipoPersonaje, int> atrapadosPorTipo;
}

// Cerebro del simulacro: estado, cronómetro, rescates, misiones extra, victoria/derrota y reinicio.
public class GestorSimulacro : MonoBehaviour
{
    public static GestorSimulacro Instancia { get; private set; }

    [Header("Inicio de la emergencia")]
    [SerializeField] float segundosAntesDeAlarma = 25f;   // 0 = solo con el pulsador

    [Header("Objetivos")]
    [SerializeField] int personasAtrapadasObjetivo = 3;
    [SerializeField] int misionesExtraObjetivo = 1;
    [SerializeField] float tiempoLimite = 420f;            // segundos de emergencia (0 = sin límite)
    [SerializeField] float esperaMaximaSeguidores = 20f;

    [Header("Eventos")]
    [SerializeField] UnityEvent alIniciarEmergencia;

    public event Action<EstadoSimulacro> AlCambiarEstado;
    public event Action<string> AlAvisar;
    public event Action<ResultadoSimulacro> AlTerminar;

    public EstadoSimulacro Estado { get; private set; } = EstadoSimulacro.Normal;
    public float TiempoEmergencia { get; private set; }
    public float TiempoLimite => tiempoLimite;
    public float SegundosParaAlarma => Mathf.Max(0f, segundosAntesDeAlarma - Time.timeSinceLevelLoad);
    public int PersonasRescatadas { get; private set; }
    public int PersonasAtrapadasTotales { get; private set; }
    public int PersonasAtrapadasObjetivo => personasAtrapadasObjetivo;
    public int MisionesExtraObjetivo => misionesExtraObjetivo;
    public int EvacuadosNPC { get; private set; }
    public int TotalNPC { get; private set; }
    public int PersonasGuiadas { get; private set; }
    public int SeguidoresActivos { get; private set; }
    public int PuntajeTotal { get; private set; }
    public int PuntajeMaximo { get; private set; }
    // En la cancha, sin seguidores pendientes y con atrapados aún por rescatar: el jugador decide si termina.
    public bool EsperandoDecision { get; private set; }
    public int RescatadosDe(TipoPersonaje t) => rescatadosPorTipo.TryGetValue(t, out int n) ? n : 0;
    public int AtrapadosDe(TipoPersonaje t) => atrapadosPorTipo.TryGetValue(t, out int n) ? n : 0;
    readonly Dictionary<TipoPersonaje, int> rescatadosPorTipo = new Dictionary<TipoPersonaje, int>();
    readonly Dictionary<TipoPersonaje, int> atrapadosPorTipo = new Dictionary<TipoPersonaje, int>();

    // Nombre de cada misión extra registrada y si ya se completó.
    public IReadOnlyDictionary<string, bool> MisionesExtra => misionesExtra;
    readonly Dictionary<string, bool> misionesExtra = new Dictionary<string, bool>();

    bool jugadorEnZonaSegura;
    float tiempoEsperando;

    public bool Terminado => Estado == EstadoSimulacro.Victoria || Estado == EstadoSimulacro.Derrota;

    void Awake()
    {
        Instancia = this;
        Time.timeScale = 1f;
    }

    void OnDestroy()
    {
        if (Instancia == this) Instancia = null;
    }

    void Start()
    {
        if (segundosAntesDeAlarma > 0f)
        {
            Invoke(nameof(IniciarEmergenciaPorTiempo), segundosAntesDeAlarma);
        }
    }

    void IniciarEmergenciaPorTiempo()
    {
        IniciarEmergencia("Detector de humo del Piso 3");
    }

    public void IniciarEmergencia() { IniciarEmergencia("Alarma"); }

    public void IniciarEmergencia(string causa)
    {
        if (Estado != EstadoSimulacro.Normal) return;
        CancelInvoke(nameof(IniciarEmergenciaPorTiempo));
        Estado = EstadoSimulacro.Emergencia;
        TiempoEmergencia = 0f;
        Debug.Log("¡Empezó la emergencia! Causa: " + causa);
        alIniciarEmergencia?.Invoke();
        AlCambiarEstado?.Invoke(Estado);
        Avisar("¡ALARMA DE INCENDIO! (" + causa + ") Rescata a los atrapados y evacúa a la cancha.");
    }

    void Update()
    {
        if (Estado != EstadoSimulacro.Emergencia) return;

        TiempoEmergencia += Time.deltaTime;
        if (tiempoLimite > 0f && TiempoEmergencia >= tiempoLimite)
        {
            Terminar(false, "Se acabó el tiempo: el edificio quedó lleno de humo.");
            return;
        }

        // Si el jugador ya está en la cancha, espera un poco a quienes lo siguen. Si todavía quedan
        // atrapados, no termina solo: puede volver por más (más puntaje) o pulsar T para terminar.
        EsperandoDecision = false;
        if (jugadorEnZonaSegura)
        {
            tiempoEsperando += Time.deltaTime;
            if (SeguidoresActivos <= 0 || tiempoEsperando >= esperaMaximaSeguidores)
            {
                if (PersonasRescatadas >= PersonasAtrapadasTotales) { EvaluarFinal(); return; }
                EsperandoDecision = true;
                if (Keyboard.current != null && (Keyboard.current.tKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame))
                    EvaluarFinal();
            }
        }
    }

    public void Avisar(string mensaje)
    {
        AlAvisar?.Invoke(mensaje);
    }

    // ---------- Registro desde otros scripts ----------
    public void RegistrarPersonaAtrapada() { RegistrarPersonaAtrapada(TipoPersonaje.Estudiante); }
    public void RegistrarPersonaAtrapada(TipoPersonaje tipo)
    {
        PersonasAtrapadasTotales++;
        PuntajeMaximo += PuntajePersonaje.Puntos(tipo);
        atrapadosPorTipo[tipo] = AtrapadosDe(tipo) + 1;
    }
    public void RegistrarNPC() { TotalNPC++; }

    public void RegistrarMisionExtra(string nombre)
    {
        if (!misionesExtra.ContainsKey(nombre)) misionesExtra.Add(nombre, false);
    }

    public void CompletarMisionExtra(string nombre)
    {
        RegistrarMisionExtra(nombre);
        if (misionesExtra[nombre]) return;
        misionesExtra[nombre] = true;
        Avisar("Misión completada: " + nombre);
    }

    public int MisionesExtraCompletadas
    {
        get { int n = 0; foreach (bool v in misionesExtra.Values) if (v) n++; return n; }
    }

    public void SeguidorIniciado() { SeguidoresActivos++; }

    public void PersonaRescatada(string nombre) { PersonaRescatada(nombre, TipoPersonaje.Estudiante); }

    public void PersonaRescatada(string nombre, TipoPersonaje tipo)
    {
        PersonasRescatadas++;
        SeguidoresActivos = Mathf.Max(0, SeguidoresActivos - 1);
        int pts = PuntajePersonaje.Puntos(tipo);
        PuntajeTotal += pts;
        rescatadosPorTipo[tipo] = RescatadosDe(tipo) + 1;
        string quien = tipo == TipoPersonaje.Decano ? "al " + nombre : "a " + nombre;
        Avisar("¡Rescataste " + quien + "! +" + pts + " pts  (" + PersonasRescatadas + "/" + PersonasAtrapadasTotales
            + ", mín. " + personasAtrapadasObjetivo + "  ·  PUNTAJE: " + PuntajeTotal + " pts)");
    }

    public void RegistrarEvacuado() { EvacuadosNPC++; }
    public void RegistrarGuiada() { PersonasGuiadas++; }

    // ---------- Zona segura ----------
    public void JugadorEntroZonaSegura()
    {
        if (Estado == EstadoSimulacro.Normal)
        {
            Avisar("Todavía no hay emergencia. Vuelve a clases.");
            return;
        }
        if (Estado != EstadoSimulacro.Emergencia) return;
        jugadorEnZonaSegura = true;
        tiempoEsperando = 0f;
        if (SeguidoresActivos > 0) Avisar("Llegaste al punto de encuentro. Esperando a quienes te siguen...");
        else if (PersonasRescatadas < PersonasAtrapadasTotales)
            Avisar("En la cancha: pulsa [T] para terminar o vuelve al edificio por más atrapados (más puntaje).");
    }

    public void JugadorSalioZonaSegura()
    {
        jugadorEnZonaSegura = false;
    }

    void EvaluarFinal()
    {
        bool rescates = PersonasRescatadas >= personasAtrapadasObjetivo;
        bool misiones = MisionesExtraCompletadas >= misionesExtraObjetivo;
        if (rescates && misiones)
        {
            Terminar(true, PersonasRescatadas >= PersonasAtrapadasTotales
                ? "¡Rescataste a TODOS los atrapados, evacuaste a tiempo y cumpliste las misiones!"
                : "Evacuaste a tiempo, rescataste a los atrapados y cumpliste las misiones.");
        }
        else
        {
            string falta = !rescates
                ? "Quedaron personas atrapadas (" + PersonasRescatadas + "/" + personasAtrapadasObjetivo + ")."
                : "No completaste ninguna misión extra.";
            Terminar(false, "Saliste con vida, pero el simulacro falló: " + falta);
        }
    }

    public void JugadorMurio(string causa)
    {
        Terminar(false, causa);
    }

    void Terminar(bool exito, string motivo)
    {
        if (Terminado) return;
        Estado = exito ? EstadoSimulacro.Victoria : EstadoSimulacro.Derrota;
        CancelInvoke();

        var resultado = new ResultadoSimulacro
        {
            exito = exito,
            motivo = motivo,
            tiempoEvacuacion = TiempoEmergencia,
            rescatadas = PersonasRescatadas,
            rescatadasObjetivo = personasAtrapadasObjetivo,
            atrapadasTotales = PersonasAtrapadasTotales,
            misionesExtra = MisionesExtraCompletadas,
            misionesExtraTotales = misionesExtra.Count,
            misionesExtraObjetivo = misionesExtraObjetivo,
            evacuadosNPC = EvacuadosNPC,
            totalNPC = TotalNPC,
            guiadas = PersonasGuiadas,
            misionesCompletadas = new List<string>(),
            puntaje = PuntajeTotal,
            puntajeMaximo = PuntajeMaximo,
            rescatadosPorTipo = new Dictionary<TipoPersonaje, int>(rescatadosPorTipo),
            atrapadosPorTipo = new Dictionary<TipoPersonaje, int>(atrapadosPorTipo)
        };
        foreach (var par in misionesExtra) if (par.Value) resultado.misionesCompletadas.Add(par.Key);

        Debug.Log((exito ? "ÉXITO: " : "FRACASO: ") + motivo + " Puntaje: " + PuntajeTotal);
        AlCambiarEstado?.Invoke(Estado);
        AlTerminar?.Invoke(resultado);
    }

    public void Reiniciar()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}
