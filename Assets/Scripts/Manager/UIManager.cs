using System.Collections.Generic;
using UnityEngine;

public class UIManager : Singleton<UIManager>
{
    Dictionary<System.Type, UICanvas> canvasActive = new Dictionary<System.Type, UICanvas>();
    Dictionary<System.Type, UICanvas> canvasPrefabs = new Dictionary<System.Type, UICanvas>();
    [SerializeField] Transform parent;

    public void OnInit()
    {
        //load UI prefabs tu resources/UI
        UICanvas[] prefabs = Resources.LoadAll<UICanvas>("UI/");
        for (int i = 0; i < prefabs.Length; i++)
        {
            canvasPrefabs.Add(prefabs[i].GetType(), prefabs[i]);
        }
    }
    //mo canvas
    public T OpenUI<T>() where T : UICanvas
    {
        T canvas = GetUI<T>();
        canvas.Setup();
        canvas.Open();

        return canvas as T;
    }
    //dong canvas sau time s
    public void CloseUI<T>(float time) where T : UICanvas
    {
        if (IsUIOpened<T>())
        {
            canvasActive[typeof(T)].InstantClose();
        }
    }
    //dong canvas ngay lap tuc
    public void CloseUIDirectly<T>() where T : UICanvas
    {
        if (IsUIOpened<T>())
        {
            canvasActive[typeof(T)].InstantClose();
        }
    }
    //kiem tra canvas da duoc load chua
    public bool IsUILoaded<T>() where T : UICanvas
    {
        return canvasActive.ContainsKey(typeof(T)) && canvasActive[typeof(T)] != null;
    }
    //kiem tra canvas da duoc mo chua
    public bool IsUIOpened<T>() where T : UICanvas
    {
        return IsUILoaded<T>() && canvasActive[typeof(T)].gameObject.activeSelf;
    }
    //lay canvas trong active
    public T GetUI<T>() where T : UICanvas
    {
        if (!IsUILoaded<T>())
        {
            T prefabs = GetUIprefab<T>();
            T canvas = Instantiate(prefabs);
            canvasActive[typeof(T)] = canvas;
        }
        return canvasActive[typeof(T)] as T;
    }
    //get prefabs
    private T GetUIprefab<T>() where T : UICanvas
    {
        return canvasPrefabs[typeof(T)] as T;
    }
    //dong tat ca canvas
    public void CloseAll()
    {
        foreach (var canvas in canvasActive)
        {
            if (canvas.Value != null && canvas.Value.gameObject.activeSelf)
            {
                canvas.Value.Close(0);
            }
        }
    }
}