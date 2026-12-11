// Soi giao diện (không thuộc bản build): đặt góc xoay / khoảng cách camera của bàn. Tham số: [yaw, dist]
using System.Reflection;
using UnityEngine;

public static class Cam
{
    public static string Set(float yaw, float dist)
    {
        var t = Object.FindAnyObjectByType<Table>();
        var f = BindingFlags.NonPublic | BindingFlags.Instance;
        typeof(Table).GetField("yaw", f).SetValue(t, yaw);
        typeof(Table).GetField("dist", f).SetValue(t, dist);
        typeof(Table).GetField("idle", f).SetValue(t, false);
        return "ok";
    }
}
