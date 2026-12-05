using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

public class PlayerInteract : MonoBehaviour
{
    [Header("Interaction")]
    public float interactRange = 3f;
    public TextMeshProUGUI promptLabel;

    private PlayerControls controls;
    private Interactable hovering;

    void Awake()
    {
        controls = new PlayerControls();
        controls.Player.Interact.performed += ctx => TryInteract();
    }

    void OnEnable()  { if (controls != null) controls.Enable(); }
    void OnDisable() { if (controls != null) controls.Disable(); }

    void TryInteract()
    {
        if (hovering == null) return;
        if (SkillUI.IsOpen || DialogueUI.IsOpen) return;   // menus/dialogue swallow the press
        hovering.OnInteract(gameObject);
    }

    void Update()
    {
        Camera cam = Camera.main;
        if (cam == null) { hovering = null; return; }

        // MENU/DIALOGUE LOCKOUT: no raycasting while menus are up
        if (SkillUI.IsOpen || DialogueUI.IsOpen)
        {
            ClearHover();
            return;
        }

        Ray ray = new Ray(cam.transform.position, cam.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, interactRange))
        {
            hovering = hit.collider.GetComponentInParent<Interactable>();
        }
        else
        {
            hovering = null;
        }

        if (promptLabel != null)
            promptLabel.text = hovering != null ? hovering.InteractionPrompt : "";
    }

    void ClearHover()
    {
        hovering = null;
        if (promptLabel != null) promptLabel.text = "";
    }

    void OnDestroy() => controls?.Dispose();
}
