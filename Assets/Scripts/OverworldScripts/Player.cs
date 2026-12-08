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

    static bool returningFromFight = false;
    static bool level1Completed = false; // <--- Ricorda che il livello 1 è stato completato

    void Start()
    {
        startPosition = transform.position;
        levelPosition = GameObject.FindGameObjectWithTag("Level1").transform.position;

        if (returningFromFight)
        {
            transform.position = levelPosition;
            targetPosition = levelPosition;
            isOnLevel = true;
            returningFromFight = false;
            level1Completed = true; // <--- Segna il livello come completato al rientro
        }
        else
        {
            targetPosition = startPosition;
        }
    }

    void Update()
    {
        if (PauseManager.isPaused) return;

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

        // entra nella fight  solo se sei sul livello E non lo hai ancora completato (!level1Completed)
        if (isOnLevel && !level1Completed && Input.GetKeyDown(KeyCode.Space))
        {
            returningFromFight = true;
            SceneManager.LoadScene("FightScene1");
        }
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Level1"))
        {
            isOnLevel = true;
        }
    }

    void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Level1"))
        {
            isOnLevel = false;
        }
    }
}
