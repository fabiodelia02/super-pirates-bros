using UnityEngine;
using UnityEngine.SceneManagement;

public class MapPlayer : MonoBehaviour
{
    float speed = 5;
    Vector3 startPosition;
    Vector3 levelPosition;
    Vector3 targetPosition;
    bool isMoving = false;
    bool isOnLevel = false;

    void Start()
    {
        // Salva il punto di partenza e trova automaticamente dove si trova Level1
        startPosition = transform.position;
        targetPosition = startPosition;
        levelPosition = GameObject.FindGameObjectWithTag("Level1").transform.position;
    }

    void Update()
    {
        // Con un singolo clic su D o A imposta la destinazione e avvia la camminata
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

        // lo fa andare fluido fino a quando non raggiunge il livello
        if (isMoving)
        {
            transform.position = Vector3.MoveTowards(transform.position, targetPosition, speed * Time.deltaTime);

            if (Vector3.Distance(transform.position, targetPosition) < 0.01f)
            {
                transform.position = targetPosition;
                isMoving = false;
            }
        }

        if (isOnLevel && Input.GetKeyDown(KeyCode.Space))
        {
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
