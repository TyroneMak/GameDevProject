using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.GlobalIllumination;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    public static PlayerController instance;
    private PlayerInformation playerinfo;

    public InputActionReference playerMove, playerSprint, playerJump;
    public InputActionReference playerLook;
    public InputActionReference playerInteract;

    public Camera viewCam;
    public Rigidbody theRB;

    private Vector2 mouseInput;
    public float mouseSensitivity = 0.1f;
    private float moveSpeed;
    public float walkSpeed = 3f, sprintSpeed = 5f;

    public float range = 1f, maxMass = 0.15f; // % in decimal * their own mass
    public float terminalVelocity = 50f;

    public bool holding;
    private GameObject heldObject;
    public bool interactButtonPressed;
    private bool jumpPressed;//, interactButtonPressed;
    public bool isGrounded, usedStamina;
    private float absMin;

    private float lastSprint;
    public float sprintTickRate = 0.2f;

    public float jumpVelocity = 15f;
    public float staminaSprint = 1f, staminaJump = 3f, oxygenJump = 1f;


    void Awake()
    {
        instance = this;
    }

    // Start is called before the first frame update
    void Start()
    {
        isGrounded = false;
        usedStamina = false;
        absMin = 0.01f;
        lastSprint = 0f;
        maxMass *= theRB.mass; 
        playerinfo = PlayerInformation.instance;
        holding = false;
    }

    // Update is called once per frame
    void Update()
    {
        Sprint();

        //player view
        mouseInput = new Vector2(playerLook.action.ReadValue<Vector2>().x, playerLook.action.ReadValue<Vector2>().y) * mouseSensitivity;
        transform.rotation = Quaternion.Euler(transform.rotation.eulerAngles.x, transform.rotation.eulerAngles.y + mouseInput.x, transform.rotation.eulerAngles.z);
        viewCam.transform.localRotation = Quaternion.Euler(viewCam.transform.localRotation.eulerAngles + new Vector3(-mouseInput.y, 0f, 0f)); 

        //Debug.Log(theRB.velocity.y);

        if (playerJump.action.WasPressedThisFrame()){
            jumpPressed = true;
        }
        if (!isGrounded){
            usedStamina = true;
        }

        // for interact raycast used 
        // if distance < reach && tag == interactable && interactable object mass < Maxlift && interact.action.waspressedthisframe
            // player can interact
        // else 
            // player can only push 
        if (playerInteract.action.WasPressedThisFrame()){
            interactButtonPressed = true;
        }
        if (interactButtonPressed){
            Interact(); // if object mass > x player can push and pull but cant lift (need gear???)
            interactButtonPressed = false;
        }

        Terminal();
    }

    // fixed rate (50 per sec) 
    // for physics so isnt tied to framerate (e.g. fallout 4)
    void FixedUpdate()
    {
        //player movement
        Vector2 move = playerMove.action.ReadValue<Vector2>();
        Vector3 direction = (transform.forward * move.y + transform.right * move.x) * moveSpeed;
        Vector3 tempMove = theRB.velocity; 
        tempMove.x = direction.x;
        tempMove.z = direction.z;
        theRB.velocity = tempMove;

        Jump();
        ObjectHold();
    }

    public void Sprint(){
        if (playerSprint.action.IsPressed() && playerinfo.currentStamina >= staminaSprint){
            moveSpeed = sprintSpeed;
            if (Math.Abs(theRB.velocity.x) > absMin || Math.Abs(theRB.velocity.z) > absMin){
                usedStamina = true;
                if (Time.time - lastSprint > sprintTickRate){
                    playerinfo.StaminaChange(-staminaSprint);
                    lastSprint = Time.time;
                }
            }
            else if(!(Math.Abs(theRB.velocity.x) > absMin || Math.Abs(theRB.velocity.z) > absMin)){
                usedStamina = false;
            }
        }
        else if(moveSpeed != walkSpeed){
            moveSpeed = walkSpeed;
            usedStamina = false;
        }
    }

    public void Jump(){
        if (jumpPressed && playerinfo.currentStamina >= staminaJump){
            if (isGrounded){
                Vector3 tempJump = theRB.velocity;
                tempJump.y = jumpVelocity;
                theRB.velocity = tempJump;
                isGrounded = false;
                playerinfo.StaminaChange(-staminaJump);
                playerinfo.OxygenChange(-oxygenJump);
            }
            jumpPressed = false;
        }
        else if (Math.Abs(theRB.velocity.y) > absMin){
            isGrounded = false;
        }
        else if (Math.Abs(theRB.velocity.y) <= absMin){
            isGrounded = true;
            usedStamina = false;
        }
    }

    private void Interact(){
        if (holding){
            heldObject.transform.GetComponent<Rigidbody>().useGravity = true;
            heldObject = null;
            holding = false;
            // apply velocity to object based on player movement and camera sway (depends on mass)
        }
        else{
            Ray ray = viewCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            RaycastHit hit;
            if (Physics.Raycast(ray, out hit)){
                if (hit.transform.CompareTag("LooseObject") && hit.distance < range){ // range and mass increases when player holding out gravGun gear
                    if (hit.transform.GetComponent<Rigidbody>().mass < maxMass){
                        heldObject = hit.transform.gameObject;
                        Debug.Log("can pick up");
                        // pick up object
                        // turn off gravity
                        holding = true;
                        hit.transform.GetComponent<Rigidbody>().useGravity = false;
                    }
                    else{
                        Debug.Log("cant pick up");
                        // push/pull object
                    }
                    // pulls obj infront of player to the right
                }
            }
        }
    }

    private void ObjectHold(){
        if (holding && heldObject != null){
            //velocity swinging the object around depends on mass of object
            heldObject.transform.position = transform.position + transform.forward + transform.right * 0.4f;
        }
    }

    private void Terminal(){ 
        if (theRB.velocity.y < -terminalVelocity && theRB.useGravity){
            theRB.useGravity = false;
            Vector3 v = theRB.velocity;   
            v.y = -terminalVelocity;
            theRB.velocity = v;
        }
    }
}
