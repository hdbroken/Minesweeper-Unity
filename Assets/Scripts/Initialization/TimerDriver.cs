using UnityEngine;

public class TimerDriver : MonoBehaviour
{
    private GameTimer _timer;

    public void Initialize(GameTimer timer)
    {
        Release();
        _timer = timer;
    }

    public void Release()
    {
        _timer?.Stop();
        _timer = null;
    }

    private void Update()
    {
        if (_timer != null && _timer.IsRunning)
            _timer.Update(Time.unscaledDeltaTime);
    }
}
