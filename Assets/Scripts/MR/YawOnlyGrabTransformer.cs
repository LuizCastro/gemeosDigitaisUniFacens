using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

/// <summary>
/// Limita a rotação da maquete ao eixo vertical (Y): ao pegar com uma ou duas mãos,
/// ela pode ser girada sobre a mesa, mas nunca inclinada.
/// Deve rodar DEPOIS do XRGeneralGrabTransformer (ordem definida nas listas
/// "Starting Single/Multiple Grab Transformers" do XRGrabInteractable).
/// </summary>
public class YawOnlyGrabTransformer : XRBaseGrabTransformer
{
    protected override RegistrationMode registrationMode => RegistrationMode.SingleAndMultiple;

    public override void Process(XRGrabInteractable grabInteractable, XRInteractionUpdateOrder.UpdatePhase updatePhase, ref Pose targetPose, ref Vector3 localScale)
    {
        targetPose.rotation = YawOnly(targetPose.rotation);
    }

    /// <summary>Mantém só a componente de giro em torno do eixo Y do mundo.</summary>
    public static Quaternion YawOnly(Quaternion q)
    {
        Vector3 fwd = Vector3.ProjectOnPlane(q * Vector3.forward, Vector3.up);
        if (fwd.sqrMagnitude < 1e-6f) // olhando reto para cima/baixo: usa o eixo "right"
            fwd = Vector3.Cross(Vector3.ProjectOnPlane(q * Vector3.right, Vector3.up), Vector3.up);
        if (fwd.sqrMagnitude < 1e-6f) return Quaternion.identity;
        return Quaternion.LookRotation(fwd.normalized, Vector3.up);
    }
}
