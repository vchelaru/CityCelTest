using CarPhysics;

namespace CityCelTest;

/// <summary>The gas in the player's cars. Each has its own tank, full at the beginning, which stays as it is while another car is driven.</summary>
public sealed partial class CityGame
{
    readonly Dictionary<string, Tank> _tanks = new();                    // by file

    /// <summary>In the driven car.</summary>
    internal double GasLiters => _car.Tank?.Liters ?? TankSize;
    /// <summary>What fits into it.</summary>
    internal float TankSize => _car.Values.Tank;
    /// <summary>0 to 1.</summary>
    float GasShare => _car.Tank is { } tank ? (float)(tank.Liters / TankSize) : 1;

    /// <summary>Puts gas into the driven car, as much as fits.</summary>
    internal void AddGas(double liters)
    {
        if (_car.Tank is not { } tank) return;
        tank.Liters = Math.Clamp(tank.Liters + liters, 0, TankSize);
        NoteGas();
    }

    internal string GasShown => _dashboard.GasShown;
    internal void FillTank() => AddGas(TankSize);

    /// <summary>The driven car has its own tank from here on. The automatic runs never run dry, nor does a car whose file has no tank.</summary>
    void TakeTank()
    {
        if (_runs.Active || _robot != null || TankSize == 0) { _car.Tank = null; return; }
        if (!_tanks.TryGetValue(DrivenFile, out var tank)) _tanks[DrivenFile] = tank = new(TankSize);
        tank.Liters = Math.Min(tank.Liters, TankSize);                   // H may have made it smaller
        _car.Tank = tank;
        NoteGas();
    }

    /// <summary>For a recorded drive.</summary>
    internal void TakeGas(double? liters) => _car.Tank = liters is { } l ? new(l) : null;

    void NoteGas() => Session?.Note(SessionLog.GasText(_car.Tank!.Liters));
}
