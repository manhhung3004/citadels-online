// Dùng khi soi giao diện trong Play Mode (không thuộc bản build): tạo phòng → 3 bot → bắt đầu ván.
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;

var c = Object.FindAnyObjectByType<Client>();
var t = typeof(Client);
var f = BindingFlags.NonPublic | BindingFlags.Instance;
string code = "Q" + "ABCDEFGHJK"[Random.Range(0, 10)] + "Z" + "23456789"[Random.Range(0, 8)];
t.GetMethod("Connect", f).Invoke(c, new object[] { code, "create" });
for (int i = 0; i < 50 && t.GetField("roomInfo", f).GetValue(c) == null; i++) await Task.Delay(100);
var emit = t.GetMethod("Emit", f);
for (int i = 0; i < 3; i++) { emit.Invoke(c, new object[] { "addBot", null }); await Task.Delay(300); }
emit.Invoke(c, new object[] { "start", null });
await Task.Delay(1500);
return code;
