using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public abstract class ItemBehaviour : MonoBehaviour
{
    public ItemData data;
    protected PlayerInformation PlayerInfo => PlayerInformation.instance;
    protected PlayerController PlayerControl => PlayerController.instance;
    public bool Picked {get; set;}
    public bool Equipable {get; set;}
    
    public virtual void SetActive(bool active){
        enabled = active;
    }

    public virtual void RemoveFromInv(){
        enabled = false;
    }
}
