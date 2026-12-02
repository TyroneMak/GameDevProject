using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Bullet : MonoBehaviour
{
    private PlayerController playerControl;

    public float damageAmount = 5f;
    public float bulletSpeed = 5f;
    public Rigidbody bulletRB;
    private Vector3 direction;
    private float range;
    private Vector3 initialPosition;

    // Start is called before the first frame update
    void Start()
    {
        playerControl = PlayerController.instance;
        range = playerControl.gameObject.GetComponent<Gun>().range;
        bulletRB.velocity = transform.up * bulletSpeed;
        initialPosition = transform.position;
    }

    void Update()
    {
        // Destroy the bullet if it goes out of range
        if (Vector3.Distance(transform.position, initialPosition) >= range){
            Destroy(gameObject);
        }
    }

    // Update is called once per frame
    void FixedUpdate()
    {

    }

    private void OnTriggerEnter(Collider other){
        if (other.isTrigger || other.CompareTag("Player")){
            return;
        } 

        Debug.Log("Bullet hit: " + other.name);
        if (other.CompareTag("Enemy")){
            //other.GetComponent<MonsterFunctions>().TakeDamage(damageAmount);
            Destroy(gameObject);
        }
        else{
            Destroy(gameObject);
        }
    }
}
