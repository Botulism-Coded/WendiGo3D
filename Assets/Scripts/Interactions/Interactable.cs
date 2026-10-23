using UnityEngine;

public abstract class Interactable : MonoBehaviour
{
    public virtual string InteractionPrompt => "Interact";
    public abstract void OnInteract(GameObject interactor);
}
