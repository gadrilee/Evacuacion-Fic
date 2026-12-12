using UnityEngine;
using UnityEngine.AI;

// Animación ligera del personaje caricatura: balancea brazos y piernas según la velocidad del
// NavMeshAgent, agrega un leve rebote al caminar y, si la persona está atrapada o desorientada,
// levanta los brazos pidiendo ayuda. Los pies quedan siempre apoyados en y = 0 local.
public class AnimacionPersona : MonoBehaviour
{
    [SerializeField] Transform cuerpo;
    [SerializeField] Transform brazoIzq, brazoDer, piernaIzq, piernaDer, cabeza;
    [SerializeField] float anguloPaso = 32f;
    [SerializeField] float alturaRebote = 0.04f;

    NavMeshAgent agente;
    PersonaAtrapada atrapada;
    PersonaEvacuando evacuando;
    Vector3 posCuerpo;
    Quaternion rotBrazoIzq, rotBrazoDer, rotCabeza;
    float fase;

    void Awake()
    {
        agente = GetComponent<NavMeshAgent>();
        atrapada = GetComponent<PersonaAtrapada>();
        evacuando = GetComponent<PersonaEvacuando>();
        if (cuerpo != null) posCuerpo = cuerpo.localPosition;
        if (brazoIzq != null) rotBrazoIzq = brazoIzq.localRotation;
        if (brazoDer != null) rotBrazoDer = brazoDer.localRotation;
        if (cabeza != null) rotCabeza = cabeza.localRotation;
        fase = Random.value * 10f;
    }

    void Update()
    {
        bool pideAyuda = (atrapada != null && atrapada.PuedeInteractuar) || (evacuando != null && evacuando.PuedeInteractuar);
        float rapidez = agente != null ? agente.velocity.magnitude : 0f;
        float k = Mathf.Clamp01(rapidez / 1.4f);
        fase += Time.deltaTime * (2f + rapidez * 2.2f);
        float s = Mathf.Sin(fase * 2f);

        if (piernaIzq != null) piernaIzq.localRotation = Quaternion.Euler(s * anguloPaso * k, 0f, 0f);
        if (piernaDer != null) piernaDer.localRotation = Quaternion.Euler(-s * anguloPaso * k, 0f, 0f);

        if (pideAyuda)
        {
            float ola = Mathf.Sin(Time.time * 7f + fase) * 18f;
            if (brazoIzq != null) brazoIzq.localRotation = Quaternion.Euler(0f, 0f, -165f + ola);
            if (brazoDer != null) brazoDer.localRotation = Quaternion.Euler(0f, 0f, 165f - ola);
            if (cabeza != null) cabeza.localRotation = rotCabeza * Quaternion.Euler(-8f, Mathf.Sin(Time.time * 2.5f) * 20f, 0f);
            if (cuerpo != null) cuerpo.localPosition = posCuerpo + Vector3.up * Mathf.Abs(Mathf.Sin(Time.time * 5f)) * 0.03f;
            return;
        }
        if (brazoIzq != null) brazoIzq.localRotation = rotBrazoIzq * Quaternion.Euler(-s * anguloPaso * 0.9f * k, 0f, 0f);
        if (brazoDer != null) brazoDer.localRotation = rotBrazoDer * Quaternion.Euler(s * anguloPaso * 0.9f * k, 0f, 0f);
        if (cabeza != null) cabeza.localRotation = rotCabeza * Quaternion.Euler(0f, 0f, Mathf.Sin(fase) * 3f * k);
        if (cuerpo != null) cuerpo.localPosition = posCuerpo + Vector3.up * Mathf.Abs(Mathf.Sin(fase * 2f)) * alturaRebote * k;
    }
}
