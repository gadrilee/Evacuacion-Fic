using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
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

        // Si el jugador ya está en la cancha, espera un poco a quienes lo siguen.
        if (jugadorEnZonaSegura)
        {
            tiempoEsperando += Time.deltaTime;
            if (SeguidoresActivos <= 0 || tiempoEsperando >= esperaMaximaSeguidores)
            {
                EvaluarFinal();
            }
        }
    }

    public void Avisar(string mensaje)
    {
        AlAvisar?.Invoke(mensaje);
    }

    // ---------- Registro desde otros scripts ----------
    public void RegistrarPersonaAtrapada() { PersonasAtrapadasTotales++; }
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

    public void PersonaRescatada(string nombre)
    {
        PersonasRescatadas++;
        SeguidoresActivos = Mathf.Max(0, SeguidoresActivos - 1);
        Avisar(nombre + " está a salvo (" + PersonasRescatadas + "/" + personasAtrapadasObjetivo + ")");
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
            Terminar(true, "Evacuaste a tiempo, rescataste a los atrapados y cumpliste las misiones.");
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
            misionesCompletadas = new List<string>()
        };
        foreach (var par in misionesExtra) if (par.Value) resultado.misionesCompletadas.Add(par.Key);

        Debug.Log((exito ? "ÉXITO: " : "FRACASO: ") + motivo);
        AlCambiarEstado?.Invoke(Estado);
        AlTerminar?.Invoke(resultado);
    }

    public void Reiniciar()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}
