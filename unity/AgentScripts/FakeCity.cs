// Soi giao diện (không thuộc bản build): nạp vào bàn 3D 5 người, thành phố có đủ màu / giá / kỳ quan.
using Newtonsoft.Json.Linq;
using UnityEngine;

JObject D(int id, string color, int cost, string key) => new JObject { ["id"] = id, ["color"] = color, ["cost"] = cost, ["key"] = key };
var cities = new[]
{
    new JArray(D(1, "yellow", 3, "manor"), D(2, "yellow", 4, "castle"), D(3, "yellow", 5, "palace"), D(4, "blue", 1, "temple"), D(5, "blue", 3, "monastery"), D(6, "blue", 5, "cathedral")),
    new JArray(D(7, "red", 1, "watchtower"), D(8, "red", 3, "barracks"), D(9, "red", 5, "fortress"), D(10, "green", 1, "tavern"), D(11, "green", 2, "market"), D(12, "green", 4, "harbor"), D(13, "green", 5, "townhall")),
    new JArray(D(14, "purple", 6, "a"), D(15, "purple", 6, "b"), D(16, "purple", 6, "c"), D(17, "purple", 6, "d")),
    new JArray(D(18, "yellow", 5, "palace"), D(19, "blue", 2, "church"), D(20, "red", 2, "prison")),
    new JArray(),
};
var players = new JArray();
for (int i = 0; i < 5; i++) players.Add(new JObject { ["name"] = "P" + i, ["gold"] = 2 + i * 2, ["handCount"] = 3, ["citySize"] = cities[i].Count, ["city"] = cities[i], ["chars"] = new JArray(), ["hasCrown"] = i == 1 });
var g = new JObject { ["me"] = 0, ["actor"] = 2, ["players"] = players };
Object.FindAnyObjectByType<Table>().Sync(g);
return "ok";
