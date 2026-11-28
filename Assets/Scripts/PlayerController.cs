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

    public InputActionReference playerMove;
    public InputActionReference playerLook;
    public InputActionReference playerSprint;
    public InputActionReference playerJump;
    public InputActionReference playerInteract;

    public Camera viewCam;
    public Rigidbody theRB;

    private Vector2 mouseInput;
    public float mouseSensitivity = 0.1f;
    private float moveSpeed;
    public float walkSpeed = 3f;
    public float sprintSpeed = 5f;

    public float range = 1f;
    public float maxMass = 0.15f;
    public float terminalVelocity = 50f;

    private bool jumpPressed;
    public bool isGrounded;
    public bool usedStamina;
    private float absMin;

    private float lastJump;
    private float lastSprint;
    private float jumpBuffer;
    public float sprintTickRate = 0.2f;

    public float jumpVelocity = 15f;
    public float staminaSprint = -1f;
    public float staminaJump = -3f;
    public float oxygenJump = -1f;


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
        lastJump = 0f;
        lastSprint = 0f;
        maxMass *= theRB.mass; 
        playerinfo = PlayerInformation.instance;
        Vector3 gravacceleration = Physics.gravity;
        float temp = Math.Abs(gravacceleration.y);
        jumpBuffer = jumpVelocity/temp;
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
            if (Math.Abs(theRB.velocity.y) < absMin && Time.time - lastJump > jumpBuffer){
                isGrounded = true;
            }
            usedStamina = true;
        }

        // for interact raycast used 
        // if distance < reach && tag == interactable && interactable object mass < Maxlift && interact.action.waspressedthisframe
            // player can interact
        // else 
            // player can only push 
        if (playerInteract.action.WasPressedThisFrame()){
            interact(); // if object mass > x player can push and pull but cant lift (need gear???)
        }

        if (!isGrounded && Math.Abs(theRB.velocity.y) < absMin && Time.time - lastJump > jumpBuffer){
            isGrounded = true;
        }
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
        Terminal();
    }

    public void Sprint(){
        if (playerSprint.action.IsPressed() && playerinfo.currentStamina > 0){
            moveSpeed = sprintSpeed;
            if (Math.Abs(theRB.velocity.x) > absMin || Math.Abs(theRB.velocity.z) > absMin){
                usedStamina = true;
                if (Time.time - lastSprint > sprintTickRate){
                    playerinfo.StaminaChange(staminaSprint);
                    lastSprint = Time.time;
                }
            }
            else if(!(Math.Abs(theRB.velocity.x) > absMin || Math.Abs(theRB.velocity.z) > absMin)){
                usedStamina = false;
            }
        }
        else if(!(playerSprint.action.IsPressed() && playerinfo.currentStamina > 0)){
            moveSpeed = walkSpeed;
            usedStamina = false;
        }
    }

    public void Jump(){
        if (jumpPressed){
            if (isGrounded){
                Vector3 tempJump = theRB.velocity;
                tempJump.y = jumpVelocity;
                theRB.velocity = tempJump;
                isGrounded = false;
                lastJump = Time.time;
                playerinfo.StaminaChange(staminaJump);
                playerinfo.OxygenChange(oxygenJump);
            }
            jumpPressed = false;
        }
    }

    private void interact(){
        Ray ray = viewCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        RaycastHit hit;
        if (Physics.Raycast(ray, out hit)){
            if (hit.transform.tag == "looseObject" && hit.distance < range){
                if (hit.transform.GetComponent<Rigidbody>().mass < maxMass){
                    
                }
                else{
                    
                }
                // pulls obj infront of player to the right
            }
        }
    }

    private void Terminal(){ 
        if (theRB.velocity.y < -terminalVelocity){
            Vector3 v = theRB.velocity;   
            v.y = -terminalVelocity;
            theRB.velocity = v;
        }
    }
}
