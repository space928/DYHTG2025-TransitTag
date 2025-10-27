using NaughtyAttributes;
using System;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    [SerializeField]
    private Vector2 centrePoint;
    [SerializeField]
    private Vector2[] endZones;
    [SerializeField]
    private DateTime startTime;
    [OnValueChanged("SetStartTime")]
    [SerializeField]
    private string startTimeStr;
    [SerializeField]
    private double gameDuration;
    [SerializeField]
    private int initialCoins;

    [SerializeField]
    private CameraController cameraController;
    [SerializeField]
    private TransitSimulator transitSimulator;
    [SerializeField]
    private MapManager mapManager;
    [SerializeField]
    private PlayerController playerController;

    public DateTime GameTime => gameTime;
    public MapManager MapManager => mapManager;
    public TransitSimulator TransitSimulator => transitSimulator;
    public CameraController CameraController => cameraController;

    private DateTime gameTime;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        ResetGame();
    }

    // Update is called once per frame
    void Update()
    {
        gameTime = gameTime.AddSeconds(Time.deltaTime);
    }

    public void SetStartTime()
    {
        startTime = DateTime.Parse(startTimeStr);
        Debug.Log($"{startTime} {startTimeStr}");
    }

    [Button]
    public void ResetGame()
    {
        SetStartTime(); 
        gameTime = startTime;
        transitSimulator.Reload();

        var startPos = Helpers.LatLongToVec3(new Position(centrePoint.x, centrePoint.y));
        cameraController.transform.position = startPos;

        //transitSimulator.Reset();
        playerController.transform.position = startPos;
        playerController.coins = initialCoins;
        playerController.Reload();
    }
}
