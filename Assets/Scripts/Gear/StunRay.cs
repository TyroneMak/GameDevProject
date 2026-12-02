using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class StunRay : MonoBehaviour
{
    private PlayerController playerControl;
    public Vector3 hitPoint;
    private Vector3 initialPosition;

    public float lifeTime = 1f;
    private float range;
    private float stretch;

    // Start is called before the first frame update
    void Start()
    {
        playerControl = PlayerController.instance;
        range = playerControl.gameObject.GetComponent<StunGun>().range;
        initialPosition = transform.position;
        stretch = 0f;

        Scale();
    }

    // Update is called once per frame
    void Update()
    { 
        lifeTime -= Time.deltaTime;
        if (lifeTime <= 0){
            Destroy(gameObject);
        }
    }

    private void Scale(){
        if (hitPoint == Vector3.zero){
            stretch = range;
        } 
        else{
            stretch = Vector3.Distance(hitPoint, initialPosition);
        }
        transform.localScale = new Vector3(transform.localScale.x, transform.localScale.y, stretch);
        transform.position = (initialPosition + hitPoint) * 0.5f;
    }
}
