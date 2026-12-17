using UnityEngine;

[DefaultExecutionOrder(100)]
public class LevelIndicators : MonoBehaviour
{
    public float targetDiameter = 1.6f;

    void Start()
    {
        int nextLevel = Player.NextLevel;

        for (int i = 1; i < Player.LevelCount; i++)
        {
            GameObject levelObj = GameObject.Find("Level" + i);
            if (levelObj == null) continue;

            Transform red = levelObj.transform.Find("LevelIndicator_Red");
            Transform blue = levelObj.transform.Find("LevelIndicator_Blue");

            bool completed = Player.IsLevelCompleted(i);
            bool reachable = i == nextLevel;

            if (red != null) red.gameObject.SetActive(reachable && !completed);
            if (blue != null) blue.gameObject.SetActive(completed);

            Transform shown = completed ? blue : (reachable ? red : null);
            if (shown != null) FitToLevel(shown);
        }

        Debug.Log("[LevelIndicators] Modelli dei livelli aggiornati (prossimo livello: " + nextLevel + ").");
    }

    void FitToLevel(Transform indicator)
    {
        Renderer[] renderers = indicator.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

        float diameter = Mathf.Max(bounds.size.x, bounds.size.z);
        if (diameter < 0.0001f) return;

        indicator.localScale *= targetDiameter / diameter;
    }
}
