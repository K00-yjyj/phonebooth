using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace FS_OfficePack
{
    public class SimpleOpenClose : MonoBehaviour
    {
        [Header("Animation Settings")]
        public bool objectOpen;
        public bool objectOpenAdditional;
        public GameObject animateAdditional;

        private Animator myAnimator;
        private Animator additionalAnimator;
        private bool hasAdditional = false;
        private float myNormalizedTime;

        void Start()
        {
            // Fetch local animator or parent animator if missing on current GameObject
            myAnimator = GetComponent<Animator>();
            if (myAnimator == null)
            {
                myAnimator = GetComponentInParent<Animator>();
            }

            // Set initial animation state
            if (myAnimator != null && objectOpen)
            {
                myAnimator.Play("Open", 0, 1.0f);
            }

            // Setup secondary target animator if assigned (e.g., double doors)
            if (animateAdditional != null)
            {
                SimpleOpenClose additionalScript = animateAdditional.GetComponent<SimpleOpenClose>();
                if (additionalScript != null)
                {
                    additionalAnimator = animateAdditional.GetComponent<Animator>();
                    if (additionalAnimator == null)
                    {
                        additionalAnimator = animateAdditional.GetComponentInParent<Animator>();
                    }

                    hasAdditional = true;
                    objectOpenAdditional = additionalScript.objectOpen;
                }
                else
                {
                    hasAdditional = false;
                }
            }
            else
            {
                hasAdditional = false;
            }
        }

        // Triggered via BroadcastMessage("ObjectClicked") from SimplePlayerUse
        public void ObjectClicked()
        {
            if (myAnimator == null) return;

            AnimatorStateInfo stateInfo = myAnimator.GetCurrentAnimatorStateInfo(0);
            myNormalizedTime = stateInfo.normalizedTime;

            // Single object animation
            if (!hasAdditional)
            {
                if (myNormalizedTime >= 1.0f)
                {
                    if (objectOpen)
                    {
                        myAnimator.Play("Close", 0, 0.0f);
                        objectOpen = false;
                    }
                    else
                    {
                        myAnimator.Play("Open", 0, 0.0f);
                        objectOpen = true;
                    }
                }
            }
            // Dual/Linked object animation (e.g., double doors)
            else if (hasAdditional && myNormalizedTime >= 1.0f)
            {
                SimpleOpenClose additionalScript = animateAdditional.GetComponent<SimpleOpenClose>();

                if (objectOpen)
                {
                    myAnimator.Play("Close", 0, 0.0f);
                    objectOpen = false;

                    if (additionalScript != null)
                    {
                        additionalScript.objectOpenAdditional = false;
                    }

                    if (objectOpenAdditional && additionalAnimator != null)
                    {
                        additionalAnimator.Play("Close", 0, 0.0f);
                        objectOpenAdditional = false;

                        if (additionalScript != null)
                        {
                            additionalScript.objectOpen = false;
                        }
                    }
                }
                else
                {
                    myAnimator.Play("Open", 0, 0.0f);
                    objectOpen = true;

                    if (additionalScript != null)
                    {
                        additionalScript.objectOpenAdditional = true;
                    }

                    if (!objectOpenAdditional && additionalAnimator != null)
                    {
                        additionalAnimator.Play("Open", 0, 0.0f);
                        objectOpenAdditional = true;

                        if (additionalScript != null)
                        {
                            additionalScript.objectOpen = true;
                        }
                    }
                }
            }
        }
    }
}