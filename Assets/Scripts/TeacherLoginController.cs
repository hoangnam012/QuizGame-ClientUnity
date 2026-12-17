using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class TeacherLoginController : MonoBehaviour
{
    [Header("UI References")]
    public TMP_InputField usernameInput;
    public TMP_InputField passwordInput;
    public TMP_InputField serverIpInput;
    public TMP_Text statusText;

    [Header("Server & Scene")]
    public string defaultServerIp = "127.0.0.1";
    public int serverPort = 8888;
    public string createQuestionSceneName = "CreateQuestion";
    public string signUpSceneName = "SignUp";

    private readonly object _lock = new object();
    private string _pendingError;
    private bool _loginSuccess;
    private int _loggedTeacherId;
    private string _loggedUsername;
    private int _loggedAvatarIndex;
    private bool _subscribed;

    private void OnEnable()
    {
        SubscribeNetwork();
    }

    private void Start()
    {
        SubscribeNetwork();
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

    public async void OnBtnLoginClicked()
    {
        string username = usernameInput != null ? usernameInput.text.Trim() : string.Empty;
        string password = passwordInput != null ? passwordInput.text : string.Empty;

        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
        {
            SetStatus("Vui lòng nhập đầy đủ tài khoản và mật khẩu.");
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

        SetStatus("Đang đăng nhập...");
        nm.SendPacket($"TEACHER_LOGIN:{username}:{password}");
    }

    public void OnBtnGoToSignUpClicked()
    {
        SceneManager.LoadScene(signUpSceneName);
    }

    private void HandleServerMessage(string message)
    {
        if (message.StartsWith("TEACHER_LOGIN_SUCCESS:", StringComparison.Ordinal))
        {
            string[] parts = message.Split(':');
            if (parts.Length >= 3 && int.TryParse(parts[1], out int teacherId))
            {
                int avatarIdx = 0;
                if (parts.Length >= 4)
                {
                    int.TryParse(parts[3].Trim(), out avatarIdx);
                }

                lock (_lock)
                {
                    _loggedTeacherId = teacherId;
                    _loggedUsername = parts[2].Trim();
                    _loggedAvatarIndex = avatarIdx;
                    _loginSuccess = true;
                }
            }
        }
        else if (message.StartsWith("TEACHER_LOGIN_FAIL:", StringComparison.Ordinal))
        {
            string reason = message.Substring("TEACHER_LOGIN_FAIL:".Length).Trim();
            lock (_lock)
            {
                _pendingError = reason switch
                {
                    "INVALID_CREDENTIALS" => "Sai tài khoản hoặc mật khẩu.",
                    "ALREADY_LOGGED_IN" => "Tài khoản này đang đăng nhập ở máy khác.",
                    _ => $"Đăng nhập thất bại: {reason}"
                };
            }
        }
    }

    private void Update()
    {
        bool goNext = false;
        int teacherId = 0;
        string teacherName = null;
        int avatarIdx = 0;
        string err = null;

        lock (_lock)
        {
            if (_loginSuccess)
            {
                _loginSuccess = false;
                goNext = true;
                teacherId = _loggedTeacherId;
                teacherName = _loggedUsername;
                avatarIdx = _loggedAvatarIndex;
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

        if (goNext)
        {
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.TeacherId = teacherId;
                NetworkManager.Instance.TeacherUsername = teacherName;
                NetworkManager.Instance.TeacherAvatarIndex = avatarIdx;
            }

            PlayerPrefs.SetInt("TeacherId", teacherId);
            PlayerPrefs.SetString("TeacherUsername", teacherName);
            PlayerPrefs.SetInt("TeacherAvatarIndex", avatarIdx);
            PlayerPrefs.Save();

            SceneManager.LoadScene(createQuestionSceneName);
        }
    }

    private void SetStatus(string msg)
    {
        Debug.Log($"[TeacherLogin] {msg}");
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
