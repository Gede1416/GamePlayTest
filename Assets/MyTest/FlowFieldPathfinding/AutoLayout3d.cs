using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class AutoLayout3d : MonoBehaviour
{
    public int XCount; // 横向数量
    public int YCount; // 纵向数量
    public int XP; // 横向偏移
    public int YP; // 纵向偏移
    public GameObject layoutObject;

    private List<GameObject> gameObjects = new();

    void OnEnable()
    {
        layoutObject.SetActive(false);

        for (int i = 0; i < XCount; i++)
        {
            for (int j = 0; j < YCount; j++)
            {
                Vector3 pos = layoutObject.transform.position;
                pos += Vector3.right * i * XP;
                pos += -Vector3.forward * j * YP;
                gameObjects.Add(Instantiate(layoutObject, pos, layoutObject.transform.rotation));
                gameObjects.Last().SetActive(true);
            }
        }
    }

    void OnDisable()
    {
        foreach (var o in gameObjects)
        {
            Destroy(o);
        }
        gameObjects.Clear();
    }
}
