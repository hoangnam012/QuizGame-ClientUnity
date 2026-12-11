using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class TeacherSignUpController : MonoBehaviour
{
    [Header("UI References")]
    public TMP_InputField usernameInput;
    public TMP_InputField passwordInput;
    public TMP_InputField confirmPasswordInput;
    public TMP_InputField serverIpInput;
    public TMP_Text statusText;

    [Header("Chọn Avatar ban đầu")]
    public Sprite[] avatarOptions;
    public Image avatarPreviewImage;
    public int selectedAvatarIndex = 0;

    [Header("Server & Scene")]
    public string defaultServerIp = "127.0.0.1";
    public int serverPort = 8888;
    public string loginSceneName = "SignUp"; // Trong dự án hiện tại, scene SignUp.unity đang chứa UI Đăng nhập

    private readonly object _lock = new object();
    private bool _signUpSuccess;
    private string _pendingError;
    private bool _subscribed;

    private void OnEnable()
    {
        SubscribeNetwork();
    }

    private void Start()
    {
        SubscribeNetwork();
        RefreshAvatarPreview();
    }

    public void SelectAvatar(int index)
    {
        if (avatarOptions == null || avatarOptions.Length == 0) return;
        selectedAvatarIndex = Mathf.Clamp(index, 0, avatarOptions.Length - 1);
        RefreshAvatarPreview();
    }

    public void OnBtnNextAvatarClicked()
    {
        if (avatarOptions == null || avatarOptions.Length == 0) return;
        selectedAvatarIndex = (selectedAvatarIndex + 1) % avatarOptions.Length;
        RefreshAvatarPreview();
    }

    public void OnBtnPrevAvatarClicked()
    {
        if (avatarOptions == null || avatarOptions.Length == 0) return;
        selectedAvatarIndex = (selectedAvatarIndex - 1 + avatarOptions.Length) % avatarOptions.Length;
        RefreshAvatarPreview();
    }

    private void RefreshAvatarPreview()
    {
        if (avatarPreviewImage == null || avatarOptions == null || avatarOptions.Length == 0) return;
        int idx = Mathf.Clamp(selectedAvatarIndex, 0, avatarOptions.Length - 1);
        if (avatarOptions[idx] != null)
        {
            avatarPreviewImage.sprite = avatarOptions[idx];
            avatarPreviewImage.color = Color.white;
        }
    }

    private void SubscribeNetwork()
    {
        NetworkManager nm = NetworkManager.EnsureInstance();
        if (!_subscribed && nm != null)
        {
            nm.OnMessageReceived += HandleServerMessage;
            _subscribed = true;
        }
    }

    public async void OnBtnSignUpClicked()
    {
        string username = usernameInput != null ? usernameInput.text.Trim() : string.Empty;
        string password = passwordInput != null ? passwordInput.text : string.Empty;
        string confirm = confirmPasswordInput != null ? confirmPasswordInput.text : string.Empty;

        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password) || string.IsNullOrEmpty(confirm))
        {
            SetStatus("Vui lòng nhập đầy đủ thông tin.");
            return;
        }

        if (password != confirm)
        {
            SetStatus("Mật khẩu nhập lại không khớp.");
            return;
        }

        if (username.Contains(":") || password.Contains(":"))
        {
            SetStatus("Tài khoản và mật khẩu không được chứa dấu ':'.");
            return;
        }

        NetworkManager nm = NetworkManager.EnsureInstance();
        SubscribeNetwork();

        if (!nm.IsConnected)
        {
            string ip = serverIpInput != null && !string.IsNullOrWhiteSpace(serverIpInput.text)
                ? serverIpInput.text.Trim()
                : defaultServerIp;

            SetStatus("Đang kết nối server...");
            bool ok = await nm.ConnectToServerAsync(ip, serverPort);
            if (!ok)
            {
                SetStatus("Không kết nối được tới Server.");
                return;
            }
        }

        SetStatus("Đang đăng ký tài khoản...");
        nm.SendPacket($"TEACHER_SIGNUP:{username}:{password}:{selectedAvatarIndex}");
    }

    public void OnBtnBackToLoginClicked()
    {
        SceneManager.LoadScene(loginSceneName);
    }

    private void HandleServerMessage(string message)
    {
        if (message == "TEACHER_SIGNUP_SUCCESS")
        {
            lock (_lock)
            {
                _signUpSuccess = true;
            }
        }
        else if (message.StartsWith("TEACHER_SIGNUP_FAIL:", StringComparison.Ordinal))
        {
            string reason = message.Substring("TEACHER_SIGNUP_FAIL:".Length).Trim();
            lock (_lock)
            {
                _pendingError = reason == "USERNAME_EXISTS"
                    ? "Tên tài khoản đã tồn tại."
                    : $"Đăng ký thất bại: {reason}";
            }
        }
    }

    private void Update()
    {
        bool success = false;
        string err = null;

        lock (_lock)
        {
            if (_signUpSuccess)
            {
                _signUpSuccess = false;
                success = true;
            }

            if (!string.IsNullOrEmpty(_pendingError))
            {
                err = _pendingError;
                _pendingError = null;
            }
        }

        if (!string.IsNullOrEmpty(err))
        {
            SetStatus(err);
        }

        if (success)
        {
            SetStatus("Đăng ký thành công! Đang chuyển sang đăng nhập...");
            SceneManager.LoadScene(loginSceneName);
        }
    }

    private void SetStatus(string msg)
    {
        Debug.Log($"[TeacherSignUp] {msg}");
        if (statusText != null) statusText.text = msg;
    }

    private void OnDestroy()
    {
        if (_subscribed && NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnMessageReceived -= HandleServerMessage;
        }
    }
}
