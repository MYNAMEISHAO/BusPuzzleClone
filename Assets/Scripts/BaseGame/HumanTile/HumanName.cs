using UnityEngine;

namespace BusPuzzle3D
{
    public sealed class HumanName : MonoBehaviour
    {
        GameObject label;
        Transform namePoint;
        Camera view;
        bool selected;

        public void Initialize(Transform point)
        {
            namePoint=point;
            view=Camera.main;
            selected=true;
            label=gameObject;
            transform.localPosition=Vector3.zero;
            transform.localRotation=Quaternion.identity;
            label.SetActive(false);
        }
        public void SetRunning(bool running)
        {
            if(label!=null)label.SetActive(selected && running);
        }

        void LateUpdate()
        {
            if(label==null || !label.activeSelf || namePoint==null)return;
            label.transform.position=namePoint.position;
            if(view!=null)label.transform.rotation=view.transform.rotation;
        }
        void OnDisable(){SetRunning(false);}
    }
}

