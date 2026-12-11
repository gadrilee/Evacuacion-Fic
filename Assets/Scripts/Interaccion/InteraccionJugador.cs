using UnityEngine;
using UnityEngine.InputSystem;

// Lanza un rayo desde el centro de la cámara, detecta objetos IInteractuable
// y los activa con la acción "Interact" (tecla E).
public class InteraccionJugador : MonoBehaviour
{
    [SerializeField] Camera camara;
    [SerializeField] InputActionReference accionInteractuar;
    [SerializeField] float alcance = 2.8f;
    [SerializeField] LayerMask capas = ~0;

    readonly RaycastHit[] impactos = new RaycastHit[16];

    public IInteractuable Actual { get; private set; }

    // Texto listo para el HUD, por ejemplo "[E] Ayudar a la persona".
    public string TextoIndicacion
    {
        get
        {
            if (Actual == null || (Actual as Object) == null) return "";
            return "[E] " + Actual.TextoInteraccion;
        }
    }

    void Awake()
    {
        if (camara == null) camara = GetComponentInChildren<Camera>();
    }

    void OnEnable()
    {
        if (accionInteractuar != null) accionInteractuar.action.Enable();
    }

    void Update()
    {
        Actual = BuscarInteractuable();

        bool pulsado = accionInteractuar != null
            ? accionInteractuar.action.WasPressedThisFrame()
            : Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;

        if (pulsado && Actual != null)
        {
            Actual.Interactuar(gameObject);
        }
    }

    IInteractuable BuscarInteractuable()
    {
        if (camara == null) return null;
        Ray rayo = camara.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        int cantidad = Physics.RaycastNonAlloc(rayo, impactos, alcance, capas, QueryTriggerInteraction.Collide);
        System.Array.Sort(impactos, 0, cantidad, ComparadorDistancia.Instancia);

        for (int i = 0; i < cantidad; i++)
        {
            Collider col = impactos[i].collider;
            if (col.transform.IsChildOf(transform)) continue;   // ignora al propio jugador y lo que lleva en la mano

            IInteractuable objeto = col.GetComponentInParent<IInteractuable>();
            if (objeto != null && objeto.PuedeInteractuar) return objeto;

            // Una pared sólida corta el rayo; los triggers (humo, zonas) se atraviesan.
            if (!col.isTrigger) break;
        }
        return null;
    }

    class ComparadorDistancia : System.Collections.Generic.IComparer<RaycastHit>
    {
        public static readonly ComparadorDistancia Instancia = new ComparadorDistancia();
        public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
    }
}
