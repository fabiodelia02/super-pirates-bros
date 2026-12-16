using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Player : MonoBehaviour
{
    float speed = 5;
    Vector3[] waypoints = new Vector3[4];
    int currentWaypoint = 0;
    Vector3 targetPosition;
    bool isMoving = false;
    bool isTransitioning = false;
    const int TRANSITION_PANEL_START = 2200;

    static int lastCompletedLevel = 0; //il livello appena completato diventa il waypoint di ritorno
    static bool returningFromFight = false;
    static bool[] levelsCompleted = new bool[4];

    public RectTransform transitionPanel;
    public float transitionSpeed = 2000;

    Quaternion rightRotation;
    Quaternion leftRotation;

    void Start()
    {
        // salva la rotazione attuale (verso destra) e calcola quella girata di 180°
        rightRotation = transform.rotation;
        leftRotation = Quaternion.AngleAxis(180, Vector3.up) * rightRotation;

        waypoints[0] = transform.position;
        waypoints[1] = GetLevelPosition("Level1");
        waypoints[2] = GetLevelPosition("Level2");
        waypoints[3] = GetLevelPosition("Level3");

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

    Vector3 GetLevelPosition(string levelTag)
    {
        GameObject levelObj = GameObject.Find(levelTag); // trova il livello in cui entrare per tag
        if (levelObj != null)
        {
            return new Vector3(levelObj.transform.position.x, transform.position.y, levelObj.transform.position.z);
        }
        return transform.position;
    }

    void Update()
    {
        if (PauseManager.isPaused || isTransitioning) return;

        if (!isMoving)
        {
            // avanza solo se il livello è completato
            if (Input.GetKeyDown(KeyCode.D) && currentWaypoint < waypoints.Length - 1
                && (currentWaypoint == 0 || levelsCompleted[currentWaypoint]))
            {
                currentWaypoint++;
                targetPosition = waypoints[currentWaypoint];
                isMoving = true;
                transform.rotation = rightRotation; // gira la nave destra
            }
            else if (Input.GetKeyDown(KeyCode.A) && currentWaypoint > 0)
            {
                currentWaypoint--;
                targetPosition = waypoints[currentWaypoint];
                isMoving = true;
                transform.rotation = leftRotation; // gira la nave verso sinistra
            }
        }

        if (isMoving)
        {
            transform.position = Vector3.MoveTowards(transform.position, targetPosition, speed * Time.deltaTime);

            if (Vector3.Distance(transform.position, targetPosition) < 0.01f)
            {
                transform.position = targetPosition;
                isMoving = false;
            }
        }

        //  avvia la fight del waypoint su cui sei 
        if (!isMoving && currentWaypoint > 0 && !levelsCompleted[currentWaypoint] && Input.GetKeyDown(KeyCode.Space))
        {
            StartCoroutine(SlideAndLoad());
        }
    }

    IEnumerator SlideAndLoad()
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

        lastCompletedLevel = currentWaypoint; // waypoint 1..3 = FightScene1..3
        returningFromFight = true;
        SceneManager.LoadScene("FightScene" + currentWaypoint);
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
