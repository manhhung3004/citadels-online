// Soi giao diện (không thuộc bản build): xếp đủ 27 tượng nhân vật giữa bàn — cột = số 1–9, hàng = 3 biến thể.
using UnityEngine;

public static class Lineup
{
    public static string Show()
    {
        string[,] keys = {
            { "assassin", "thief", "magician", "king", "bishop", "merchant", "architect", "warlord", "queen" },
            { "witch", "spy", "wizard", "emperor", "abbot", "alchemist", "navigator", "diplomat", "artist" },
            { "magistrate", "blackmailer", "seer", "patrician", "cardinal", "trader", "scholar", "marshal", "taxcollector" } };
        var old = GameObject.Find("lineup");
        if (old) Object.Destroy(old);
        var root = new GameObject("lineup").transform;
        for (int row = 0; row < 3; row++)
            for (int r = 0; r < 9; r++)
            {
                var f = Table.Figure(root, keys[row, r], r + 1, 0.8f);
                f.localPosition = new Vector3((r - 4) * 0.62f, 0.04f, (row - 1) * -0.95f - 1.2f);
                f.localRotation = Quaternion.Euler(0, 20, 0);
            }
        return "ok";
    }
}
