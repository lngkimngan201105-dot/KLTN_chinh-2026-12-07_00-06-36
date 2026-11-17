using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MovingObstacle : MonoBehaviour
{
    [Header("Movement Settings")]
    public float speed = 3f;
    public float maxDistance = 6f;
    public bool moveOnXAxis = true;

    private Vector3 startPosition;
    // Start is called before the first frame update
    void Start()
    {
        startPosition = transform.position;
    }
    // Update is called once per frame
    void Update()
    {
        float pingPongValue = Mathf.PingPong(Time.time * speed, maxDistance);
        if (moveOnXAxis)
        {
            transform.position = new Vector3(startPosition.x + pingPongValue, startPosition.y, startPosition.z);
        }
        else
        {
            transform.position = new Vector3(startPosition.x, startPosition.y, startPosition.z + pingPongValue);
        }
    }
}
