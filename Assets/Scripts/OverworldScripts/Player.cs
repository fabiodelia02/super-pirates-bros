using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Player : MonoBehaviour
{

    float speed = 5;
    Vector3 startPosition;
    Vector3 levelPosition;
    Vector3 targetPosition;
    bool isMoving = false;
    bool isOnLevel = false;
    bool isTransitioning = false;
    const int TRANSITION_PANEL_START = 2200;

    static bool returningFromFight = false;
    static bool level1Completed = false;

    public RectTransform transitionPanel;
    float transitionSpeed = 2000;

    void Start()
    {
        startPosition = transform.position;

        Vector3 rawLevelPos = GameObject.FindGameObjectWithTag("Level1").transform.position;
        levelPosition = new Vector3(rawLevelPos.x, transform.position.y, rawLevelPos.z);

        
        if (transitionPanel != null)
        {
            transitionPanel.anchoredPosition = new Vector2(TRANSITION_PANEL_START, 0);
        }

        if (returningFromFight)
        {
            transform.position = levelPosition;
            targetPosition = levelPosition;
            isOnLevel = true;
            returningFromFight = false;
            level1Completed = true;
        }
        else
        {
            targetPosition = startPosition;
        }
    }

    void Update()
    {
        if (PauseManager.isPaused || isTransitioning) return;

        if (!isMoving)
        {
            if (Input.GetKeyDown(KeyCode.D))
            {
                targetPosition = levelPosition;
                isMoving = true;
            }
            else if (Input.GetKeyDown(KeyCode.A))
            {
                targetPosition = startPosition;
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

        if (isOnLevel && !level1Completed && Input.GetKeyDown(KeyCode.Space))
        {
            StartCoroutine(SlideAndLoad());
        }
    }

    IEnumerator SlideAndLoad()
    {
        isTransitioning = true;

        if (transitionPanel != null)
        {
            while (transitionPanel.anchoredPosition.x > 0)
            {
                Vector2 newPos = Vector2.MoveTowards(transitionPanel.anchoredPosition, Vector2.zero, transitionSpeed * Time.deltaTime);
                transitionPanel.anchoredPosition = newPos;
                yield return null;
            }
            transitionPanel.anchoredPosition = Vector2.zero;
        }

        returningFromFight = true;
        SceneManager.LoadScene("FightScene1");
    }

    void OnTriggerEnter(Collider collision)
    {
        if (collision.CompareTag("Level1"))
        {
            isOnLevel = true;
        }
    }

    void OnTriggerExit(Collider collision)
    {
        if (collision.CompareTag("Level1"))
        {
            isOnLevel = false;
        }
    }
}
