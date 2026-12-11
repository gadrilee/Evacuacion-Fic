using System.Collections;
using UnityEngine;

// Puerta cortafuego/cortahumo. Con E se cierra, contiene el humo de las zonas
// indicadas (ya no se activan) y completa la misión extra.
public class PuertaCortahumo : MonoBehaviour, IInteractuable
{
    public const string NombreMision = "Cerrar la puerta cortahumo";

    [SerializeField] Transform hoja;                 // la parte que gira (bisagra en su pivote)
    [SerializeField] float anguloAbierta = 95f;
    [SerializeField] float segundosCierre = 0.8f;
    [SerializeField] ZonaHumo[] zonasContenidas;
    [SerializeField] AudioSource sonido;

    bool cerrada;
    Quaternion rotacionCerrada;

    public string TextoInteraccion => "Cerrar puerta cortahumo";
    public bool PuedeInteractuar => !cerrada;

    void Awake()
    {
        if (hoja == null) hoja = transform;
        rotacionCerrada = hoja.localRotation;
        hoja.localRotation = rotacionCerrada * Quaternion.Euler(0f, anguloAbierta, 0f);
    }

    void Start()
    {
        if (GestorSimulacro.Instancia != null) GestorSimulacro.Instancia.RegistrarMisionExtra(NombreMision);
    }

    public void Interactuar(GameObject jugador)
    {
        if (cerrada) return;
        cerrada = true;
        StartCoroutine(Cerrar());
        foreach (ZonaHumo zona in zonasContenidas)
        {
            if (zona != null) zona.Contener();
        }
        if (sonido != null) sonido.Play();
        if (GestorSimulacro.Instancia != null) GestorSimulacro.Instancia.CompletarMisionExtra(NombreMision);
    }

    IEnumerator Cerrar()
    {
        Quaternion inicio = hoja.localRotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / segundosCierre)
        {
            hoja.localRotation = Quaternion.Slerp(inicio, rotacionCerrada, t);
            yield return null;
        }
        hoja.localRotation = rotacionCerrada;
    }
}
