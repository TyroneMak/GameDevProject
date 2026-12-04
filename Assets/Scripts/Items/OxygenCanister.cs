using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class OxygenCanister : ItemBehaviour
{
    private PlayerInformation playerInfo;

    public InputActionReference consumeAction;

    public float oxygenGain = 10f;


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
            playerInfo.OxygenChange(oxygenGain);
            playerInfo.ConsumeItem(this);
        }
    }
}
