using UnityEngine;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using System.Text;
using System.Linq;

public static class DiagRaycast
{
    public static string Check(float x, float y)
    {
        var es = EventSystem.current;
        var ped = new PointerEventData(es) { position = new Vector2(x, y) };
        var results = new List<RaycastResult>();
        es.RaycastAll(ped, results);
        var sb = new StringBuilder();
        sb.AppendLine($"pos=({x},{y}) hits={results.Count} screenW={Screen.width} screenH={Screen.height}");
        foreach (var r in results.Take(5))
        {
            sb.AppendLine($"  -> {r.gameObject.name} (sortingOrder={r.sortingOrder})");
        }
        return sb.ToString();
    }
}
