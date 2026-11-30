using System;

public class GameTimer
{
    private TimeSpan _elapsed;
    private bool _isRunning;
    private bool _isSuspended;
    private bool _skipResumeFrame;

    public bool IsRunning => _isRunning && !_isSuspended;
    public TimeSpan Elapsed => _elapsed;

    public void Start()
    {
        _elapsed = TimeSpan.Zero;
        _isRunning = true;
        _skipResumeFrame = false;
    }

    /// <summary>Restores accumulated time without starting the clock.</summary>
    public void RestoreStopped(TimeSpan elapsed)
    {
        if (elapsed < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(elapsed));
        }

        Reset();
        _elapsed = elapsed;
    }

    /// <summary>Starts accumulation from the current elapsed time.</summary>
    public void Resume(bool skipCurrentFrame = false)
    {
        _skipResumeFrame |= skipCurrentFrame;
        _isRunning = true;
    }

    public void Stop()
    {
        _isRunning = false;
    }

    /// <summary>Clears elapsed time and leaves the clock stopped.</summary>
    public void Reset()
    {
        _elapsed = TimeSpan.Zero;
        _isRunning = false;
        _skipResumeFrame = false;
    }

    /// <summary>Preserves elapsed time and discards the first frame delta after resuming.</summary>
    public void SetSuspended(bool suspended)
    {
        if (_isSuspended && !suspended)
        {
            _skipResumeFrame = _isRunning;
        }

        _isSuspended = suspended;
    }

    public void Update(float deltaTime)
    {
        if (!IsRunning)
        {
            return;
        }

        if (_skipResumeFrame)
        {
            _skipResumeFrame = false;
        }
        else if (deltaTime > 0f && !float.IsInfinity(deltaTime))
        {
            try
            {
                _elapsed += TimeSpan.FromSeconds(deltaTime);
            }
            catch (OverflowException)
            {
                _elapsed = TimeSpan.MaxValue;
            }
        }
    }
}
