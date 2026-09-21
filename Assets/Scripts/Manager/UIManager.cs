using System;
using System.Collections.Generic;
using UnityEngine;

public class UIManager : Singleton<UIManager>
{
    Dictionary<System.Type, UICanvas> canvasActive = new Dictionary<System.Type, UICanvas>();
    Dictionary<System.Type, UICanvas> canvasPrefabs = new Dictionary<System.Type, UICanvas>();
    [SerializeField] Transform parent;
    private bool initialized;


    public void OnInit()
    {
        if (initialized) return;
        canvasPrefabs.Clear();

        //load UI prefabs tu resources/UI
        UICanvas[] prefabs =
           Resources.LoadAll<UICanvas>("UI");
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
        OnInit();

        if (IsUILoaded<T>())
            return (T)canvasActive[typeof(T)];

        T prefab = GetUIPrefab<T>();

        if (prefab == null)
        {
            throw new InvalidOperationException(
                $"Không có prefab {typeof(T).Name} trong Resources/Prefabs/UI.");
        }

        T canvas = Instantiate(prefab, parent, false);
        canvasActive[typeof(T)] = canvas;

        return canvas;
    }
    public bool HasPrefab<T>() where T : UICanvas
    {
        OnInit();
        return GetUIPrefab<T>() != null;
    }
    //get prefabs
    private T GetUIPrefab<T>() where T : UICanvas
    {
        if (canvasPrefabs.TryGetValue(typeof(T), out UICanvas prefab))
            return (T)prefab;

        // Hỗ trợ prefab CvFail kế thừa CvLose.
        foreach (UICanvas candidate in canvasPrefabs.Values)
        {
            if (candidate is T compatible)
                return compatible;
        }

        return null;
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