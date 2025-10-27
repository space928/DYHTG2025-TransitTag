using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
//using NaughtyAttributes;

[ExecuteInEditMode]
public class MapManager : MonoBehaviour
{
    [SerializeField]
    private GameObject tilePrefab;
    [SerializeField]
    private string apiKeyPath = string.Empty;
    [SerializeField]
    private Transform camera;
    [SerializeField]
    private bool dbg_generate = false;
    [SerializeField]
    private bool dbg_reset = false;

    private string apiKey;
    private Dictionary<Vector3Int, GameObject> tiles = new();

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        ReadAPIKey();
    }

    // Update is called once per frame
    void Update()
    {
        if (dbg_reset)
        {
            if (string.IsNullOrEmpty(apiKey))
                ReadAPIKey();
            tiles.Clear();
            for (int i = transform.childCount-1; i >= 0; i--)
                DestroyImmediate(transform.GetChild(i).gameObject);
        }

        if (dbg_generate && camera != null)
        {
            CreateTiles(camera.position, 1);
        }
    }

    private void ReadAPIKey()
    {
        try
        {
            apiKey = File.ReadAllText(apiKeyPath);
        }
        catch { }
    }

    private void CreateTiles(Vector3 centre, float radius)
    {
        var pos = Helpers.Vec3ToTile(centre, 9);
        if (!tiles.ContainsKey(pos))
        {
            tiles.Add(pos, null);
            StartCoroutine(CreateTile(pos.z, pos.x, pos.y));
            Debug.Log($"Creating tile {pos.x}//{pos.y}//{pos.z}");
        }
    }

    private IEnumerator CreateTile(int z, int x, int y)
    {
        var tile = Instantiate(tilePrefab, transform);
        tile.SetActive(false);
        tiles[new(x, y, z)] = tile;

        var url = $"https://api.mapbox.com/styles/v1/space928/cjhs0uask6h8n2smdmqqpwbsb/tiles/512/{z}/{x}/{y}?access_token={apiKey}";
        using var wr = UnityWebRequest.Get(url);
        yield return wr.SendWebRequest();

        switch (wr.result)
        {
            case UnityWebRequest.Result.Success:
                //wr.downloadHandler.nativeData;
                break;
            default:
                Debug.LogWarning($"Failed to retrieve tile {x} {y} @ {z}. Error: {wr.error}");
                break;
        }

        Texture2D tex = new(512, 512);
        tex.LoadImage(wr.downloadHandler.nativeData);

        tile.GetComponent<MeshRenderer>().material.mainTexture = tex;
        tile.transform.localPosition = Helpers.TileToVec3(x, y, z);
        tile.SetActive(true);

        //Debug.Log($"Created tile from: {url}");
    }
}
