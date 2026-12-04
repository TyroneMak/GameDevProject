using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class MedKit : ItemBehaviour
{
    private PlayerInformation playerInfo;

    public InputActionReference consumeAction;

    public float healthGain = 10f;

    public void Awake()
    {
        
    }

    // Start is called before the first frame update
    void Start()
    {
        playerInfo = PlayerInformation.instance;
    }

    // Update is called once per frame
    void Update()
    {
        if (consumeAction.action.WasPressedThisFrame()){
            playerInfo.HealthChange(healthGain);
            playerInfo.ConsumeItem(this);
        }
    }
}
