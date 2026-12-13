using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class MinerDialogueUI : MonoBehaviour
{
    [Header("Começar conversa")]
    public Button talkButton;
    public float talkDistance = 4f;

    [Header("Painel de conversa")]
    public GameObject dialoguePanel;
    public TMP_InputField inputField;
    public Button sendButton;
    public Button closeButton;

    [Header("Estado do NPC")]
    public Slider affinitySlider;
    public TMP_Text moodText;

    private Behaviour[] disableWhileTalking = new Behaviour[0];

    private GameObject npc;
    private MinerAffinity affinity;
    private Transform player;
    private bool talking;

    private void Awake()
    {
        talkButton.onClick.AddListener(StartConversation);
        sendButton.onClick.AddListener(OnSend);
        closeButton.onClick.AddListener(EndConversation);
        inputField.onSubmit.AddListener(_ => OnSend());

        dialoguePanel.SetActive(false);
        talkButton.gameObject.SetActive(false);

        affinity = GetComponentInParent<MinerAffinity>();
        npc = affinity.gameObject;

        affinitySlider.minValue = affinity.minValue;
        affinitySlider.maxValue = affinity.maxValue;
        affinitySlider.interactable = false;
    }

    public void SetPlayer(Transform playerTransform)
    {
        player = playerTransform;
        disableWhileTalking = new Behaviour[]
        {
            player.GetComponentInChildren<PlayerController>(),
            player.GetComponentInChildren<BlockInteraction>(),
            player.GetComponentInChildren<Hotbar>(),
        };
    }

    private void Update()
    {
        if (npc == null || player == null) return;

        affinitySlider.value = affinity.Value;
        moodText.text = $"{MinerAffinity.MoodLabel(affinity.Mood)} ({affinity.Value:0})";

        float dist = Vector3.Distance(player.position, npc.transform.position);

        if (!talking)
        {
            bool near = dist <= talkDistance;
            talkButton.gameObject.SetActive(near);
            if (near && Keyboard.current.eKey.wasPressedThisFrame) StartConversation();
        }
        else if (Keyboard.current.escapeKey.wasPressedThisFrame || dist > talkDistance * 2.5f)
        {
            EndConversation();
        }
    }

    public void StartConversation()
    {
        talking = true;
        talkButton.gameObject.SetActive(false);
        dialoguePanel.SetActive(true);
        foreach (Behaviour b in disableWhileTalking) if (b != null) b.enabled = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        inputField.text = "";
    }

    public void EndConversation()
    {
        talking = false;
        dialoguePanel.SetActive(false);
        foreach (Behaviour b in disableWhileTalking) if (b != null) b.enabled = true;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void OnSend()
    {
        if (npc == null || string.IsNullOrWhiteSpace(inputField.text)) return;

        string message = inputField.text;
        inputField.text = "";
        npc.SendMessage("Talk", message);
        inputField.ActivateInputField();
    }
}
