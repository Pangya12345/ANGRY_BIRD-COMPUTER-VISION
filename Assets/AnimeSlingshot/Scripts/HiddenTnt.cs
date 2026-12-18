using System.Collections.Generic;
using UnityEngine;

/// <summary>Hides a few bombs in the fort, in different places every time the level opens.</summary>
public class HiddenTnt : MonoBehaviour
{
    public Tnt prefab;
    public int count = 2;
    [Tooltip("Local positions a bomb can stand at. A blocked spot is skipped.")]
    public Vector3[] spots;

    static readonly HashSet<Vector3> previous = new HashSet<Vector3>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => previous.Clear();

    void Start()
    {
        var order = new List<Vector3>(spots);
        for (int i = order.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }
        // Spots used last time go to the back, so two visits in a row never look the same.
        order.Sort((a, b) => previous.Contains(a).CompareTo(previous.Contains(b)));
        previous.Clear();

        Physics.SyncTransforms();
        int placed = 0;
        foreach (Vector3 spot in order)
        {
            if (placed == count) break;
            Vector3 at = transform.TransformPoint(spot);
            if (Physics.CheckBox(at + Vector3.up * 0.46f, new Vector3(0.36f, 0.42f, 0.36f))) continue;
            Instantiate(prefab, at + Vector3.up * 0.01f, Quaternion.Euler(0, Random.Range(-35f, 35f), 0), transform);
            previous.Add(spot);
            placed++;
        }
        if (placed < count) Debug.LogWarning($"{name}: only {placed} of {count} bombs found a free spot.");
    }
}
