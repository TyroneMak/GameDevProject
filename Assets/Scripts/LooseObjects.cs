using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class LooseObjects : MonoBehaviour
{
    private Rigidbody RB;

    // Start is called before the first frame update
    void Start()
    {
        RB = GetComponent<Rigidbody>();
        RB.maxDepenetrationVelocity = 1f;
        RB.solverIterations = 20;
        RB.solverVelocityIterations = 10;
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
