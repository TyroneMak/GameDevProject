using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ChargingZoneNew : MonoBehaviour
{
    private PlayerInformation playerinfo;

    public float oxygenCharge = 1f;
    public float electricCharge = 2f;
    public float chargeSpeed = 0.2f;
    private float tickStart;

    // Start is called before the first frame update
    void Start()
    {
        tickStart = 0f;
        playerinfo = PlayerInformation.instance;
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    void OnTriggerEnter(Collider other)
    {
        playerinfo.inZone = true;
    }

    void OnTriggerExit(Collider other)
    {
        playerinfo.inZone = false;
    }

    void OnTriggerStay(Collider other)
    {
        if (other.CompareTag("Player") && Time.time - tickStart > chargeSpeed){ // every 0.2 of a second
            playerinfo.OxygenChange(oxygenCharge);
            playerinfo.EnergyChange(electricCharge);
            tickStart = Time.time;
        }
    }
}
