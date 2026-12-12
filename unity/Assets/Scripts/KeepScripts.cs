using UnityEngine;

// Đặt sẵn trong Assets/Main.unity, không làm gì: scene có 1 MonoBehaviour thì bản build mới giữ lớp MonoScript của engine.
// Mọi component khác đều tạo bằng code → Strip Engine Code cắt mất MonoScript → console báo hàng nghìn dòng
// "Could not produce class with ID 115" mỗi lần dựng giao diện.
public class KeepScripts : MonoBehaviour { }
