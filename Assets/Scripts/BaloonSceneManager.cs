using UnityEngine;

public class BaloonSceneManager : MonoBehaviour
{
    private Material material;
    private Transform rotatingA;
    private Transform rotatingB;

    public float rotSpeed = 1f;

    void Awake()
    {
        // Cache the child references once: GetChild chains in Update are wasted work.
        Transform root = this.transform.GetChild(0);
        rotatingA = root.GetChild(1);
        rotatingB = root.GetChild(2);

        material = root.GetChild(0).GetComponent<MeshRenderer>().material;
        material.SetFloat("_X", 1f);
        material.SetFloat("_Y", 1f);
        material.SetFloat("_Z", 1f);
    }

    void Update()
    {
        float step = rotSpeed * Time.deltaTime;
        rotatingA.Rotate(Vector3.forward * step);
        rotatingB.Rotate(Vector3.forward * step);
    }

    void OnDestroy()
    {
        // .material creates an instance: destroy it to avoid leaking it.
        if (material != null) Destroy(material);
    }
}