using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public abstract class ItemBehaviour : MonoBehaviour
{
    public ItemData data;
    public bool Picked {get; set;}
    public bool Equipable {get; set;}

    public virtual void SetActive(bool active){
        enabled = active;
    }

    public virtual void RemoveFromInv(){
        enabled = false;
    }
}
