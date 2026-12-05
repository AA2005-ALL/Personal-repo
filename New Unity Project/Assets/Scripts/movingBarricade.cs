using UnityEngine;
using Unity.Netcode;

public class movingBarricade : NetworkBehaviour
{
    Rigidbody2D rb;
    [SerializeField] private Transform[] movePoints;

    private float moveSpeed = 15f;

    private float distanceToNextPoint = 1f;

    NetworkVariable<Vector3> moveAmount = new NetworkVariable<Vector3>(); 

    private int currentPointIndex = 0;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    public override void OnNetworkSpawn()
    {
        moveAmount.OnValueChanged += OnMoveAmountChanged; 
    }

    // Update is called once per frame
    void Update()
    {

    }

    private void FixedUpdate()
    {
        if(!IsServer)
        {
            return;
        }

        else
        {
            Movement();
        }
    }

    private void OnMoveAmountChanged(Vector3 previous, Vector3 current)
    {
        Movement();
    }

    private void Movement()
    {
        //Sets the nextPointPos to the currentPointIndex in the movePoints array 
        Transform nextPointPos = movePoints[currentPointIndex];

        Vector3 dirToMove = (nextPointPos.position - rb.transform.position).normalized;

        moveAmount.Value = dirToMove * moveSpeed * Time.deltaTime;

        //Moves the platform by the moveAmount 
        rb.MovePosition(rb.transform.position + moveAmount.Value);

        
        if (Vector3.Distance(transform.position, movePoints[currentPointIndex].transform.position) <= distanceToNextPoint)
        {
            Debug.Log("Should move to next platform");
            currentPointIndex++;
        }

        if(currentPointIndex == movePoints.Length)
        {
            Debug.Log("Should move to first platform");
            currentPointIndex = 0;
        }
    }
}
