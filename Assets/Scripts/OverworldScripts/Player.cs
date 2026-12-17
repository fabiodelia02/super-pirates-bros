using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Player : MonoBehaviour
{
    float speed = 10;
    Vector3[] waypoints = new Vector3[5];
    int currentWaypoint = 0;
    Vector3 targetPosition;
    bool isMoving = false;
    bool isTransitioning = false;
    int finalWaypoint = -1;
    int endWaypoint = -1;
    const int TRANSITION_PANEL_START = 2200;
    const string EndSceneName = "EndScene";

    static int lastCompletedLevel = 0; //il livello appena completato diventa il waypoint di ritorno
    static bool returningFromFight = false;
    static bool[] levelsCompleted = new bool[4];
    public const int LevelCount = 4; // waypoint 0 = partenza + 3 livelli

    public RectTransform transitionPanel;
    public float transitionSpeed = 2000;
    public float turnSpeed = 360f;

    Quaternion facingOffset;

    void Start()
    {
        // rotazione iniziale = nave rivolta verso destra (+X): da qui ricavo l'offset per puntare in qualsiasi direzione
        facingOffset = transform.rotation * Quaternion.Inverse(Quaternion.LookRotation(Vector3.right, Vector3.up));
        finalWaypoint = -1;

        waypoints[0] = transform.position;
        waypoints[1] = GetLevelPosition("Level1");
        waypoints[2] = GetLevelPosition("Level2");
        waypoints[3] = GetLevelPosition("Level3");

        Transform endObject = FindEndSceneObject();
        if (endObject != null)
        {
            endWaypoint = 4;
            waypoints[endWaypoint] = new Vector3(endObject.position.x, transform.position.y, endObject.position.z);
        }
        else
        {
            endWaypoint = -1;
        }

        // Ogni volta che si parte da zero (nuova partita o Play diretto sulla WorldMap) si riparte dai valori base.
        if (!returningFromFight)
        {
            ResetProgress();
            Rpg.Combat.CharacterProgression.ResetAll();
        }

        if (returningFromFight)
        {
            currentWaypoint = lastCompletedLevel; // riparti dal livello completato
            transform.position = waypoints[currentWaypoint];
            targetPosition = waypoints[currentWaypoint];
            levelsCompleted[lastCompletedLevel] = true; // livello precedente completato
            returningFromFight = false;

            if (transitionPanel != null)
            {
                transitionPanel.anchoredPosition = Vector2.zero;
                StartCoroutine(SlideOpen());
            }
        }
        else
        {
            targetPosition = waypoints[0];

            if (transitionPanel != null)
            {
                transitionPanel.anchoredPosition = new Vector2(TRANSITION_PANEL_START, 0);
            }
        }

    }

    public static void ResetProgress()
    {
        lastCompletedLevel = 0;
        returningFromFight = false;
        for (int i = 0; i < levelsCompleted.Length; i++) levelsCompleted[i] = false;
    }

    public static bool IsLevelCompleted(int levelIndex)
    {
        return levelsCompleted[levelIndex];
    }

    public static int NextLevel
    {
        get
        {
            for (int i = 1; i < LevelCount; i++)
            {
                if (!levelsCompleted[i]) return i;
            }
            return 0;
        }
    }

    Vector3 GetLevelPosition(string levelTag)
    {
        GameObject levelObj = GameObject.Find(levelTag); // trova il livello in cui entrare per tag
        if (levelObj != null)
        {
            return new Vector3(levelObj.transform.position.x, transform.position.y, levelObj.transform.position.z);
        }
        return transform.position;
    }

    static bool IsEndSceneName(string objectName)
    {
        if (string.IsNullOrEmpty(objectName)) return false;
        string normalized = objectName.Replace(" ", string.Empty).ToLowerInvariant();
        return normalized == "endscene";
    }

    static Transform FindEndSceneObject()
    {
        Transform[] all = FindObjectsByType<Transform>(FindObjectsInactive.Exclude);
        for (int i = 0; i < all.Length; i++)
        {
            if (IsEndSceneName(all[i].name)) return all[i];
        }
        return null;
    }

    void Update()
    {
        if (PauseManager.isPaused || isTransitioning) return;

        if (!isMoving && Input.GetMouseButtonDown(0))
        {
            int clickedWaypoint = GetClickedWaypoint();
            if (clickedWaypoint > 0 && clickedWaypoint != currentWaypoint && CanMoveTo(clickedWaypoint))
            {
                finalWaypoint = clickedWaypoint;
                AdvanceRoute();
            }
        }

        if (isMoving)
        {
            Vector3 direction = targetPosition - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction.normalized, Vector3.up) * facingOffset;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
            }

            transform.position = Vector3.MoveTowards(transform.position, targetPosition, speed * Time.deltaTime);

            if (Vector3.Distance(transform.position, targetPosition) < 0.01f)
            {
                transform.position = targetPosition;
                AdvanceRoute();
            }
        }

        // Arrivo all'object finale: la transizione parte da sola e carica EndScene.
        if (!isMoving && endWaypoint > 0 && currentWaypoint == endWaypoint)
        {
            StartCoroutine(SlideAndLoad(EndSceneName, 0));
            return;
        }

        //  avvia la fight del waypoint su cui sei
        if (!isMoving && currentWaypoint > 0 && currentWaypoint < LevelCount && !levelsCompleted[currentWaypoint]
            && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
        {
            StartCoroutine(SlideAndLoad("FightScene" + currentWaypoint, currentWaypoint));
        }
    }

    // Passa al waypoint successivo della rotta: uno alla volta verso la destinazione scelta.
    void AdvanceRoute()
    {
        if (finalWaypoint < 0 || currentWaypoint == finalWaypoint)
        {
            finalWaypoint = -1;
            isMoving = false;
            return;
        }

        int step = finalWaypoint > currentWaypoint ? 1 : -1;
        currentWaypoint += step;
        targetPosition = waypoints[currentWaypoint];
        isMoving = true;
    }

    bool CanMoveTo(int targetWaypoint)
    {
        // Andare avanti richiede che i livelli attraversati siano gia' completati, come con i vecchi tasti.
        int lastLevel = Mathf.Min(targetWaypoint, LevelCount - 1);
        for (int i = currentWaypoint; i < lastLevel; i++)
        {
            if (i > 0 && !levelsCompleted[i]) return false;
        }
        return true;
    }

    int GetClickedWaypoint()
    {
        Camera cam = Camera.main;
        if (cam == null) return -1;

        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        if (!Physics.Raycast(ray, out RaycastHit hit, 500f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            return -1;

        switch (hit.collider.gameObject.name)
        {
            case "Level1": return 1;
            case "Level2": return 2;
            case "Level3": return 3;
        }

        if (endWaypoint > 0)
        {
            Transform t = hit.collider.transform;
            while (t != null)
            {
                if (IsEndSceneName(t.name)) return endWaypoint;
                t = t.parent;
            }
        }

        return -1;
    }

    IEnumerator SlideAndLoad(string sceneName, int completedLevel)
    {
        isTransitioning = true;

        // La musica sfuma insieme alla transizione: stessa durata dello scorrimento del pannello.
        float fadeSeconds = transitionPanel != null
            ? Mathf.Abs(transitionPanel.anchoredPosition.x) / Mathf.Max(1f, transitionSpeed)
            : 0.5f;
        if (OverworldMusic.Instance != null) OverworldMusic.Instance.FadeOut(fadeSeconds);

        if (transitionPanel != null)
        {
            transitionPanel.anchoredPosition = new Vector2(TRANSITION_PANEL_START, 0);

            while (transitionPanel.anchoredPosition.x > 0)
            {
                Vector2 newPos = Vector2.MoveTowards(transitionPanel.anchoredPosition, Vector2.zero, transitionSpeed * Time.deltaTime);
                transitionPanel.anchoredPosition = newPos;
                yield return null;
            }
            transitionPanel.anchoredPosition = Vector2.zero;
        }

        // legge il ritardo deciso dal gamemanager
        if (PauseManager.sceneLoadDelay > 0)
        {
            yield return new WaitForSeconds(PauseManager.sceneLoadDelay);
        }

        if (completedLevel > 0)
        {
            lastCompletedLevel = completedLevel; // waypoint 1..3 = FightScene1..3
            returningFromFight = true;
        }
        else
        {
            returningFromFight = false;
        }
        SceneManager.LoadScene(sceneName);
    }

    IEnumerator SlideOpen()
    {
        isTransitioning = true;
        Vector2 endPosition = new Vector2(-TRANSITION_PANEL_START, 0);

        while (transitionPanel.anchoredPosition.x > -TRANSITION_PANEL_START)
        {
            Vector2 newPos = Vector2.MoveTowards(transitionPanel.anchoredPosition, endPosition, transitionSpeed * Time.deltaTime);
            transitionPanel.anchoredPosition = newPos;
            yield return null;
        }

        transitionPanel.anchoredPosition = new Vector2(TRANSITION_PANEL_START, 0);
        isTransitioning = false;
    }
}
