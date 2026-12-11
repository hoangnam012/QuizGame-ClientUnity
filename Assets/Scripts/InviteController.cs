using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public sealed class InviteController : MonoBehaviour
{
    private static InviteController _instance;
    private readonly object _messageLock = new object();
    private string _pendingInviteSender;
    private string _pendingAcceptedRoom;
    private bool _hasPendingInvite;
    private bool _hasAcceptedRoom;
    private string _pendingLog;
    private bool _hasPendingLog;
    private GameObject _popup;
    private GameObject _scenePopup;
    private TMP_Text _sceneMessageText;
    private Button _sceneAcceptButton;
    private Button _sceneCancelButton;
    private bool _subscribed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;

        GameObject root = new("InviteController");
        _instance = root.AddComponent<InviteController>();
        DontDestroyOnLoad(root);
    }

    private void Awake()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        BindScenePopup(SceneManager.GetActiveScene());
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        BindScenePopup(scene);
    }

    private void BindScenePopup(Scene scene)
    {
        _scenePopup = null;
        _sceneMessageText = null;
        _sceneAcceptButton = null;
        _sceneCancelButton = null;

        if (!scene.IsValid()) return;

        Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Transform t in allTransforms)
        {
            if (t.gameObject.scene == scene && t.name == "PopupInvite")
            {
                _scenePopup = t.gameObject;
                break;
            }
        }

        if (_scenePopup == null) return;

        Transform canvasTransform = _scenePopup.transform.Find("Canvas") ?? _scenePopup.transform;
        _sceneAcceptButton = canvasTransform.Find("ButtonAccept")?.GetComponent<Button>();
        _sceneCancelButton = canvasTransform.Find("ButtonCancel")?.GetComponent<Button>();
        _sceneMessageText = canvasTransform.Find("Text (TMP)")?.GetComponent<TMP_Text>();

        if (_sceneMessageText == null)
        {
            foreach (TMP_Text tmp in canvasTransform.GetComponentsInChildren<TMP_Text>(true))
            {
                if (tmp.GetComponentInParent<Button>() == null)
                {
                    _sceneMessageText = tmp;
                    break;
                }
            }
        }

        _scenePopup.SetActive(false);
    }

    private void Update()
    {
        if (!_subscribed && NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnMessageReceived += HandleServerMessage;
            _subscribed = true;
        }

        string inviteSender = null;
        string acceptedRoom = null;
        string pendingLog = null;
        lock (_messageLock)
        {
            if (_hasPendingInvite)
            {
                inviteSender = _pendingInviteSender;
                _hasPendingInvite = false;
            }

            if (_hasAcceptedRoom)
            {
                acceptedRoom = _pendingAcceptedRoom;
                _hasAcceptedRoom = false;
            }

            if (_hasPendingLog)
            {
                pendingLog = _pendingLog;
                _hasPendingLog = false;
            }
        }

        if (!string.IsNullOrEmpty(inviteSender))
        {
            ShowInvitePopup(inviteSender);
        }

        if (!string.IsNullOrEmpty(pendingLog))
        {
            Debug.LogWarning($"[INVITE] {pendingLog}");
        }

        if (!string.IsNullOrEmpty(acceptedRoom))
        {
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.CurrentRoomPin = acceptedRoom;
            }
            PlayerPrefs.SetString("CurrentRoomPIN", acceptedRoom);
            PlayerPrefs.Save();
            SceneManager.LoadScene("MainScene");
        }
    }

    private void HandleServerMessage(string message)
    {
        if (message.StartsWith("INVITE_RECEIVED:", StringComparison.Ordinal))
        {
            lock (_messageLock)
            {
                _pendingInviteSender = message.Substring("INVITE_RECEIVED:".Length).Trim();
                _hasPendingInvite = true;
            }
            return;
        }

        if (message.StartsWith("INVITE_ACCEPTED:", StringComparison.Ordinal))
        {
            string[] parts = message.Split(':');
            if (parts.Length >= 4)
            {
                lock (_messageLock)
                {
                    _pendingAcceptedRoom = parts[3].Trim();
                    _hasAcceptedRoom = true;
                }
            }
            return;
        }

        if (message.StartsWith("INVITE_REJECTED:", StringComparison.Ordinal) ||
            message.StartsWith("INVITE_ERROR:", StringComparison.Ordinal))
        {
            lock (_messageLock)
            {
                _pendingLog = message;
                _hasPendingLog = true;
            }
        }
    }

    private void ShowInvitePopup(string sender)
    {
        if (_scenePopup != null && _sceneAcceptButton != null && _sceneCancelButton != null)
        {
            if (_sceneMessageText != null)
            {
                _sceneMessageText.text = $"Lời mời từ {sender}";
            }

            _sceneAcceptButton.onClick.RemoveAllListeners();
            _sceneAcceptButton.onClick.AddListener(() => AcceptInvite(sender));

            _sceneCancelButton.onClick.RemoveAllListeners();
            _sceneCancelButton.onClick.AddListener(() => RejectInvite(sender));

            _scenePopup.SetActive(true);
            return;
        }

        if (_popup != null) Destroy(_popup);

        Canvas canvas = FindFirstObjectByType<Canvas>();
        if (canvas == null) return;

        _popup = new GameObject("InvitePopup");
        _popup.transform.SetParent(canvas.transform, false);

        RectTransform root = _popup.AddComponent<RectTransform>();
        root.anchorMin = new Vector2(0.5f, 0.5f);
        root.anchorMax = new Vector2(0.5f, 0.5f);
        root.pivot = new Vector2(0.5f, 0.5f);
        root.sizeDelta = new Vector2(520f, 230f);

        Image background = _popup.AddComponent<Image>();
        background.color = new Color(0.08f, 0.09f, 0.15f, 0.98f);

        GameObject title = CreateText(_popup.transform, "Thách đấu", 28, FontStyles.Bold);
        SetRect(title, new Vector2(0f, 65f), new Vector2(460f, 48f));

        GameObject message = CreateText(_popup.transform, $"{sender} muốn thách đấu bạn", 22, FontStyles.Normal);
        SetRect(message, new Vector2(0f, 20f), new Vector2(460f, 42f));

        GameObject accept = CreateButton(_popup.transform, "Chấp nhận", new Color(0.15f, 0.7f, 0.35f));
        SetRect(accept, new Vector2(-125f, -65f), new Vector2(190f, 54f));
        accept.GetComponent<Button>().onClick.AddListener(() => AcceptInvite(sender));

        GameObject reject = CreateButton(_popup.transform, "Từ chối", new Color(0.75f, 0.2f, 0.2f));
        SetRect(reject, new Vector2(125f, -65f), new Vector2(190f, 54f));
        reject.GetComponent<Button>().onClick.AddListener(() => RejectInvite(sender));
    }

    private void AcceptInvite(string sender)
    {
        string myUsername = !string.IsNullOrEmpty(NetworkManager.Instance?.CurrentUsername)
            ? NetworkManager.Instance.CurrentUsername.Trim()
            : PlayerPrefs.GetString("Username", "Player").Trim();
        if (string.IsNullOrEmpty(myUsername)) myUsername = "Player";

        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.SendPacket($"INVITE_ACCEPT:{sender}:{myUsername}");
        }
        ClosePopup();
    }

    private void RejectInvite(string sender)
    {
        string myUsername = !string.IsNullOrEmpty(NetworkManager.Instance?.CurrentUsername)
            ? NetworkManager.Instance.CurrentUsername.Trim()
            : PlayerPrefs.GetString("Username", "Player").Trim();
        if (string.IsNullOrEmpty(myUsername)) myUsername = "Player";

        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.SendPacket($"INVITE_REJECT:{sender}:{myUsername}");
        }
        ClosePopup();
    }

    private void ClosePopup()
    {
        if (_scenePopup != null)
        {
            _scenePopup.SetActive(false);
        }

        if (_popup != null) Destroy(_popup);
        _popup = null;
    }

    private static GameObject CreateText(Transform parent, string content, int size, FontStyles style)
    {
        GameObject item = new("Text");
        item.transform.SetParent(parent, false);
        TMP_Text text = item.AddComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        return item;
    }

    private static GameObject CreateButton(Transform parent, string label, Color color)
    {
        GameObject item = new(label);
        item.transform.SetParent(parent, false);
        Image image = item.AddComponent<Image>();
        image.color = color;
        item.AddComponent<Button>();
        GameObject text = CreateText(item.transform, label, 20, FontStyles.Bold);
        SetRect(text, Vector2.zero, Vector2.zero);
        RectTransform textRect = text.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
        return item;
    }

    private static void SetRect(GameObject item, Vector2 position, Vector2 size)
    {
        RectTransform rect = item.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        if (size != Vector2.zero) rect.sizeDelta = size;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (_subscribed && NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnMessageReceived -= HandleServerMessage;
        }
    }
}





