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

    int currentLevel = 0;
    static int lastCompletedLevel = 0;
    static bool returningFromFight = false;
    static bool[] levelsCompleted = new bool[4];

    public RectTransform transitionPanel;
    float transitionSpeed = 2000;

    void Start()
    {
        waypoints[0] = transform.position;
        waypoints[1] = GetLevelPosition("Level1");
        waypoints[2] = GetLevelPosition("Level2");
        waypoints[3] = GetLevelPosition("Level3");

        if (returningFromFight)
        {
            currentWaypoint = lastCompletedLevel;
            transform.position = waypoints[currentWaypoint];
            targetPosition = waypoints[currentWaypoint];
            currentLevel = lastCompletedLevel;
            levelsCompleted[lastCompletedLevel] = true;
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
        GameObject levelObj = GameObject.FindGameObjectWithTag(levelTag);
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
            if (Input.GetKeyDown(KeyCode.D) && currentWaypoint < waypoints.Length - 1)
            {
                currentWaypoint++;
                targetPosition = waypoints[currentWaypoint];
                isMoving = true;
            }
            else if (Input.GetKeyDown(KeyCode.A) && currentWaypoint > 0)
            {
                currentWaypoint--;
                targetPosition = waypoints[currentWaypoint];
                isMoving = true;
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

        if (!isMoving && currentLevel > 0 && !levelsCompleted[currentLevel] && Input.GetKeyDown(KeyCode.Space))
        {
            StartCoroutine(SlideAndLoad());
        }
    }

    IEnumerator SlideAndLoad()
    {
        isTransitioning = true;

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

        lastCompletedLevel = currentLevel;
        returningFromFight = true;
        SceneManager.LoadScene("FightScene" + currentLevel);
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

    void OnTriggerEnter(Collider collision)
    {
        if (collision.CompareTag("Level1")) currentLevel = 1;
        else if (collision.CompareTag("Level2")) currentLevel = 2;
        else if (collision.CompareTag("Level3")) currentLevel = 3;
    }

    void OnTriggerExit(Collider collision)
    {
        if (collision.CompareTag("Level1") || collision.CompareTag("Level2") || collision.CompareTag("Level3"))
        {
            currentLevel = 0;
        }
    }
}
