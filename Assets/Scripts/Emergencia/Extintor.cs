using UnityEngine;
using UnityEngine.InputSystem;

// Extintor: se recoge con E, queda en la mano y con clic izquierdo (o F) rocía
// espuma. Un rayo grueso (SphereCast) apaga los fuegos pequeños que toca.
public class Extintor : MonoBehaviour, IInteractuable
{
    [SerializeField] ParticleSystem chorro;
    [SerializeField] AudioSource sonido;
    [SerializeField] InputActionReference accionUsar;
    [SerializeField] float alcance = 4.5f;
    [SerializeField] float radioChorro = 0.45f;
    [SerializeField] float potenciaPorSegundo = 40f;
    [SerializeField] float cargaSegundos = 15f;
    [SerializeField] Vector3 posicionEnMano = new Vector3(0.35f, -0.4f, 0.65f);

    public static Extintor EnMano { get; private set; }

    bool recogido;
    float carga;
    Transform camara;
    readonly RaycastHit[] impactos = new RaycastHit[16];

    public bool Rociando { get; private set; }
    public float CargaNormalizada => cargaSegundos > 0f ? carga / cargaSegundos : 0f;
    public string TextoInteraccion => "Recoger extintor";
    public bool PuedeInteractuar => !recogido;

    void Awake()
    {
        carga = cargaSegundos;
        if (chorro != null) chorro.Stop();
    }

    void OnDestroy()
    {
        if (EnMano == this) EnMano = null;
    }

    public void Interactuar(GameObject jugador)
    {
        if (recogido) return;
        Camera cam = jugador.GetComponentInChildren<Camera>();
        if (cam == null) return;
        camara = cam.transform;
        recogido = true;
        EnMano = this;

        // Ya no choca con nada: pasa a ser parte de la vista del jugador.
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;
        transform.SetParent(camara, false);
        transform.localPosition = posicionEnMano;
        transform.localRotation = Quaternion.identity;

        if (accionUsar != null) accionUsar.action.Enable();
        if (GestorSimulacro.Instancia != null)
        {
            GestorSimulacro.Instancia.Avisar("Extintor recogido: mantén clic izquierdo (o F) para rociar. Solo apaga fuegos pequeños.");
        }
    }

    void Update()
    {
        if (!recogido) return;

        bool usar = (accionUsar != null && accionUsar.action.IsPressed())
            || (Mouse.current != null && Mouse.current.leftButton.isPressed)
            || (Keyboard.current != null && Keyboard.current.fKey.isPressed);
        if (GestorSimulacro.Instancia != null && GestorSimulacro.Instancia.Terminado) usar = false;

        bool rociar = usar && carga > 0f;
        if (rociar != Rociando)
        {
            Rociando = rociar;
            if (chorro != null) { if (rociar) chorro.Play(); else chorro.Stop(); }
            if (sonido != null) { if (rociar) sonido.Play(); else sonido.Stop(); }
            if (usar && carga <= 0f && GestorSimulacro.Instancia != null) GestorSimulacro.Instancia.Avisar("El extintor está vacío.");
        }

        if (!Rociando) return;
        carga -= Time.deltaTime;

        int n = Physics.SphereCastNonAlloc(camara.position, radioChorro, camara.forward, impactos, alcance, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            Fuego fuego = impactos[i].collider.GetComponentInParent<Fuego>();
            if (fuego != null) fuego.Apagar(potenciaPorSegundo * Time.deltaTime);
        }
    }
}
