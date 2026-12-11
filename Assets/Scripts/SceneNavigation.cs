using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneNavigation : MonoBehaviour
{
    [Header("Nút Giáo viên (tùy chọn ở SelectSubject)")]
    public GameObject btnTeacherLogout;
    public GameObject btnTeacherLogin;

    void Start()
    {
        bool isTeacher = NetworkManager.Instance != null
            ? NetworkManager.Instance.TeacherId > 0
            : PlayerPrefs.GetInt("TeacherId", 0) > 0;

        if (btnTeacherLogout != null)
        {
            btnTeacherLogout.SetActive(isTeacher);
        }

        if (btnTeacherLogin != null)
        {
            btnTeacherLogin.SetActive(!isTeacher);
        }
    }

    public void ChuyenScene(string tenScene)
    {
        if (SceneManager.GetActiveScene().name == "MainScene" && tenScene != "MainScene")
        {
            string roomPin = !string.IsNullOrEmpty(NetworkManager.Instance?.CurrentRoomPin)
                ? NetworkManager.Instance.CurrentRoomPin
                : PlayerPrefs.GetString("CurrentRoomPIN", string.Empty);

            string username = !string.IsNullOrEmpty(NetworkManager.Instance?.CurrentUsername)
                ? NetworkManager.Instance.CurrentUsername
                : PlayerPrefs.GetString("Username", string.Empty);

            if (NetworkManager.Instance != null && NetworkManager.Instance.IsConnected && !string.IsNullOrEmpty(roomPin))
            {
                NetworkManager.Instance.SendPacket($"LEAVE_ROOM:{roomPin}:{username}");
            }

            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.CurrentRoomPin = string.Empty;
            }
            PlayerPrefs.DeleteKey("CurrentRoomPIN");
            PlayerPrefs.Save();
        }

        SceneManager.LoadScene(tenScene);
    }
    public void DangXuatGiaoVien()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.LogoutTeacher();
        }
        SceneManager.LoadScene("LoginScene");
    }

    public void ThoatGame()
    {
        Application.Quit();
    }
}
