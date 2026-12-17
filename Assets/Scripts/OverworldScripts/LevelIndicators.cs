using UnityEngine;

[DefaultExecutionOrder(100)]
public class LevelIndicators : MonoBehaviour
{
    public float targetDiameter = 1.6f;
    public float indicatorHeight = 2f;
    [Tooltip("Frazione dell'altezza nascosta dentro il livello (0 = tutto visibile, 0.5 = meta').")]
    public float sinkFraction = 0.5f;
    public GameObject redIndicatorPrefab;
    public GameObject blueIndicatorPrefab;

    void Start()
    {
        int nextLevel = Player.NextLevel;
        GameObject redModel = redIndicatorPrefab != null ? redIndicatorPrefab : Resources.Load<GameObject>("LevelIndicator_Red");
        GameObject blueModel = blueIndicatorPrefab != null ? blueIndicatorPrefab : Resources.Load<GameObject>("LevelIndicator_Blue");

        for (int i = 1; i < Player.LevelCount; i++)
        {
            GameObject levelObj = GameObject.Find("Level" + i);
            if (levelObj == null) continue;

            Transform red = EnsureIndicator(levelObj.transform, "LevelIndicator_Red", redModel);
            Transform blue = EnsureIndicator(levelObj.transform, "LevelIndicator_Blue", blueModel);

            bool completed = Player.IsLevelCompleted(i);
            bool reachable = i == nextLevel;

            if (red != null) red.gameObject.SetActive(reachable && !completed);
            if (blue != null) blue.gameObject.SetActive(completed);

            Transform shown = completed ? blue : (reachable ? red : null);
            if (shown != null) FitToLevel(levelObj.transform, shown);
        }

        // EndScene e' un duplicato di Level1: sistemo i suoi indicatori come gli altri livelli.
        GameObject endObj = GameObject.Find("EndScene");
        if (endObj != null)
        {
            Transform red = EnsureIndicator(endObj.transform, "LevelIndicator_Red", redModel);
            Transform blue = EnsureIndicator(endObj.transform, "LevelIndicator_Blue", blueModel);

            bool unlocked = Player.IsLevelCompleted(1) && Player.IsLevelCompleted(2) && Player.IsLevelCompleted(3);

            if (red != null) red.gameObject.SetActive(unlocked);
            if (blue != null) blue.gameObject.SetActive(false);
            if (unlocked && red != null) FitToLevel(endObj.transform, red);
        }

        Debug.Log("[LevelIndicators] Modelli dei livelli aggiornati (prossimo livello: " + nextLevel + ", modello rosso: " + (redModel != null) + ", blu: " + (blueModel != null) + ").");
    }

    // Se il livello non ha gia' il figlio, lo crea dal modello.
    Transform EnsureIndicator(Transform level, string name, GameObject model)
    {
        Transform existing = level.Find(name);
        if (existing != null) return existing;
        if (model == null) return null;

        GameObject instance = Instantiate(model, transform);
        instance.name = name;
        instance.SetActive(false);
        return instance.transform;
    }

    void FitToLevel(Transform level, Transform indicator)
    {
        // Il livello ha scala Y 0.05: sposto l'indicatore mostrato sotto LevelIndicators,
        // cosi' non eredita la scala schiacciata, e lo normalizzo qui.
        indicator.SetParent(transform, false);
        indicator.localPosition = Vector3.zero;
        indicator.localScale = Vector3.one;
        indicator.localRotation = Quaternion.identity;

        Renderer[] renderers = indicator.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

        // Il modello e' sdraiato su un fianco: ruoto l'asse piu' corto in verticale.
        Vector3 size = bounds.size;
        Vector3 rotatedSize = size;
        if (size.z <= size.x && size.z <= size.y)
        {
            indicator.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            rotatedSize = new Vector3(size.x, size.z, size.y);
        }
        else if (size.x <= size.y && size.x <= size.z)
        {
            indicator.localRotation = Quaternion.Euler(0f, 0f, 90f);
            rotatedSize = new Vector3(size.y, size.x, size.z);
        }

        float diameter = Mathf.Max(rotatedSize.x, rotatedSize.z);
        if (diameter < 0.0001f) return;

        float scale = targetDiameter / diameter;
        indicator.localScale = Vector3.one * scale;

        Renderer levelRenderer = level.GetComponent<Renderer>();
        float baseY = levelRenderer != null ? levelRenderer.bounds.max.y : level.position.y;
        Vector3 pos = level.position;
        pos.y = baseY + rotatedSize.y * scale * (0.5f - Mathf.Clamp(sinkFraction, 0f, 1f));
        indicator.position = pos;

        Debug.Log("[LevelIndicators] " + indicator.name + " su " + level.name + ": dimensioni " + rotatedSize + ", scala " + scale + ", posizione " + indicator.position + ".");
    }
}
