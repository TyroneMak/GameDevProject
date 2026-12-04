using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ChargingZoneNew : MonoBehaviour
{
    private PlayerInformation playerInfo;

    public float oxygenCharge = 1f;
    public float electricCharge = 2f;
    public float chargeSpeed = 0.2f;
    private float tickStart;

    // Start is called before the first frame update
    void Start()
    {
        tickStart = 0f;
        playerInfo = PlayerInformation.instance;
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    void OnTriggerEnter(Collider other)
    {
        playerInfo.inZone = true;
    }

    void OnTriggerExit(Collider other)
    {
        playerInfo.inZone = false;
    }

    void OnTriggerStay(Collider other)
    {
        tickStart -= Time.deltaTime;
        if (other.CompareTag("Player") && tickStart <= 0){ // every 0.2 of a second
            playerInfo.OxygenChange(oxygenCharge);
            playerInfo.EnergyChange(electricCharge);
            tickStart = chargeSpeed;
        }
    }
}
