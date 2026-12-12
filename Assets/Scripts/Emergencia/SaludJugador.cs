using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
 
// La vida del jugador. Si toca el fuego se prende: pierde vida poco a poco,
// la pantalla se pone roja y ve llamas. El humo también quita vida,
// mucho menos si el jugador va agachado. Si la vida llega a 0, pierde.
public class SaludJugador : MonoBehaviour
{
    [Header("Vida")]
    [SerializeField] float vidaMaxima = 250f;
    [SerializeField] float danoPorSegundo = 20f;
    [SerializeField] float segundosEnLlamas = 2f;   // sigue ardiendo un rato después de salir del fuego

    [Header("Humo")]
    [SerializeField] float multiplicadorAgachado = 0.25f;   // agachado respira 4 veces menos humo
    [SerializeField] Image pantallaHumo;
 
    [Header("Referencias")]
    [SerializeField] ControladorPrimeraPersona controlador;
    [SerializeField] Slider barraVida;
    [SerializeField] TMP_Text textoVida;
    [SerializeField] Image pantallaRoja;
    [SerializeField] ParticleSystem llamasEnVista;
    [SerializeField] AudioSource sonidoQuemadura;
    [SerializeField] GameObject mensajeFinal;
 
    float vida;
    float tiempoEnLlamas;   // segundos que le quedan ardiendo
    float danoHumoPendiente;
    float tiempoSinHumo = 99f;
    float intensidadHumo;
    bool derrotado;

    public float Vida => vida;
    public float VidaMaxima => vidaMaxima;
    public bool Derrotado => derrotado;
    public bool EnHumo => tiempoSinHumo < 0.25f;
    public bool Ardiendo => tiempoEnLlamas > 0f;
 
    void Start()
    {
        vida = vidaMaxima;
        if (barraVida != null)
        {
            barraVida.maxValue = vidaMaxima;
            barraVida.value = vida;
        }
        ActualizarTextoVida();
        if (mensajeFinal != null) mensajeFinal.SetActive(false);
    }
 
    // La llama el fuego en cada cuadro mientras el jugador lo toca.
    public void Prender()
    {
        tiempoEnLlamas = segundosEnLlamas;
    }

    // La llama ZonaHumo mientras el jugador está dentro. De pie el daño es completo;
    // agachado se multiplica por multiplicadorAgachado.
    public void RecibirDanoHumo(float danoHumoPorSegundo)
    {
        float factor = controlador != null && controlador.EstaAgachado ? multiplicadorAgachado : 1f;
        danoHumoPendiente += danoHumoPorSegundo * factor * Time.deltaTime;
        tiempoSinHumo = 0f;
    }
 
    void Update()
    {
        GestorSimulacro gestor = GestorSimulacro.Instancia;
        if (derrotado)
        {
            // Sin gestor, R vuelve a cargar la escena (con gestor lo hace la pantalla de resultados).
            if (gestor == null && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
            return;
        }
        if (gestor != null && gestor.Terminado) return;
 
        bool ardiendo = tiempoEnLlamas > 0f;
        if (ardiendo)
        {
            tiempoEnLlamas -= Time.deltaTime;
            // Time.deltaTime son los segundos desde el cuadro anterior:
            // multiplicar por él hace que se pierda danoPorSegundo en cada segundo.
            vida -= danoPorSegundo * Time.deltaTime;
        }

        // Daño acumulado por el humo desde el último cuadro.
        vida -= danoHumoPendiente;
        danoHumoPendiente = 0f;
        tiempoSinHumo += Time.deltaTime;

        if (barraVida != null) barraVida.value = vida;
        ActualizarTextoVida();
        if (vida <= 0f)
        {
            Perder(ardiendo ? "Te quemaste: el fuego te alcanzó." : "Inhalaste demasiado humo. Recuerda ir agachado.");
            return;
        }
 
        MostrarQuemadura(ardiendo);
        MostrarHumo();
    }
 
    void MostrarQuemadura(bool ardiendo)
    {
        if (pantallaRoja != null)
        {
            // Cuanta menos vida, más roja la pantalla. Mientras arde, además titila.
            float alfa = (1f - vida / vidaMaxima) * 0.5f;
            if (ardiendo)
            {
                alfa += 0.15f + Mathf.PingPong(Time.time * 2f, 0.15f);
            }
            Color color = pantallaRoja.color;
            color.a = alfa;
            pantallaRoja.color = color;
        }
 
        if (llamasEnVista == null) return;
        // Enciende o apaga las llamas y el sonido solo cuando cambia el estado.
        if (ardiendo && !llamasEnVista.isPlaying)
        {
            llamasEnVista.Play();
            if (sonidoQuemadura != null) sonidoQuemadura.Play();
        }
        else if (!ardiendo && llamasEnVista.isPlaying)
        {
            llamasEnVista.Stop();
            if (sonidoQuemadura != null) sonidoQuemadura.Stop();
        }
    }

    void ActualizarTextoVida()
    {
        if (textoVida == null) return;
        int v = Mathf.CeilToInt(Mathf.Max(0f, vida));
        float pct = vidaMaxima > 0f ? vida / vidaMaxima : 0f;
        string col = pct > 0.5f ? "#FFFFFF" : pct > 0.25f ? "#FFD54A" : "#FF5555";
        textoVida.text = "<b>VIDA: <color=" + col + ">" + v + "/" + Mathf.RoundToInt(vidaMaxima) + "</color></b>";
    }

    void MostrarHumo()
    {
        if (pantallaHumo == null) return;
        float objetivo = EnHumo ? (controlador != null && controlador.EstaAgachado ? 0.25f : 0.55f) : 0f;
        intensidadHumo = Mathf.MoveTowards(intensidadHumo, objetivo, Time.deltaTime);
        Color c = pantallaHumo.color;
        c.a = intensidadHumo;
        pantallaHumo.color = c;
    }
 
    void Perder(string causa)
    {
        derrotado = true;
        vida = 0f;
        if (barraVida != null) barraVida.value = 0f;
        ActualizarTextoVida();
        if (controlador != null) controlador.enabled = false;   // ya no se mueve, y su OnDisable libera el ratón
        if (llamasEnVista != null) llamasEnVista.Stop();
        if (sonidoQuemadura != null) sonidoQuemadura.Stop();
        Debug.Log("El jugador perdió: " + causa);

        GestorSimulacro gestor = GestorSimulacro.Instancia;
        if (gestor != null)
        {
            gestor.JugadorMurio(causa);
        }
        else if (mensajeFinal != null)
        {
            mensajeFinal.SetActive(true);
        }
    }
}
