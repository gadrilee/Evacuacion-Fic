using TMPro;
using UnityEngine;

public enum EstadoSenal { Normal = 0, Emergencia = 1, Bloqueada = 2 }

// Letrero de salida. Su material usa el Shader Graph SG_SenalSalida:
// _Estado = 0 verde fijo, 1 ámbar pulsando, 2 rojo parpadeo rápido.
public class SenalSalida : MonoBehaviour
{
    [SerializeField] Renderer panel;
    [SerializeField] TMP_Text texto;
    [SerializeField] Light luzSenal;
    [SerializeField] EstadoSenal estadoInicial = EstadoSenal.Normal;

    static readonly int idEstado = Shader.PropertyToID("_Estado");
    MaterialPropertyBlock bloque;

    public EstadoSenal Estado { get; private set; }

    void Awake()
    {
        if (panel == null) panel = GetComponent<Renderer>();
        bloque = new MaterialPropertyBlock();
        Aplicar(estadoInicial);
    }

    public void SetEstado(EstadoSenal nuevo)
    {
        // Una salida bloqueada no vuelve a mostrarse como libre.
        if (Estado == EstadoSenal.Bloqueada && nuevo != EstadoSenal.Bloqueada) return;
        Aplicar(nuevo);
    }

    public void MostrarEmergencia() { SetEstado(EstadoSenal.Emergencia); }
    public void MostrarBloqueada() { SetEstado(EstadoSenal.Bloqueada); }

    void Aplicar(EstadoSenal nuevo)
    {
        Estado = nuevo;
        if (panel != null)
        {
            panel.GetPropertyBlock(bloque);
            bloque.SetFloat(idEstado, (float)nuevo);
            panel.SetPropertyBlock(bloque);
        }
        if (texto != null)
        {
            texto.text = nuevo == EstadoSenal.Bloqueada ? "BLOQUEADA" : (nuevo == EstadoSenal.Emergencia ? "SALIDA >>" : "SALIDA");
        }
        if (luzSenal != null)
        {
            luzSenal.color = nuevo == EstadoSenal.Normal ? new Color(0.1f, 1f, 0.3f)
                : (nuevo == EstadoSenal.Emergencia ? new Color(1f, 0.6f, 0.05f) : new Color(1f, 0.05f, 0.05f));
        }
    }
}
