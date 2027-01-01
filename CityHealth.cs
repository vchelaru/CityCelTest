using Microsoft.Xna.Framework;
using Online;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>The health of the cars in an event, as a bar over each that every player sees.</summary>
public sealed partial class CityGame
{
    HealthBars? _health;
    const float OverOwn = .15f;                                            // m over the roof of the own car
    const float NamesReach = 1000;                                         // m: as far away as one can find each other by a name

    readonly float[] _barAsked = [.. Enumerable.Repeat(-1f, Party.Players)], _barTried = [.. Enumerable.Repeat(-1f, Party.Players)], _barOf = [.. Enumerable.Repeat(-1f, Party.Players)];

    /// <summary>
    /// A bar over the car of this player from now on, until the next call for the same player. player: the number in the party, as in _others and _party[number]; the own car is Me, which is 0
    /// when nobody else is there. health: from 0, nothing left, to 1, whole. Negative: no bar. The bar of a player whose car isn't there is not drawn.
    /// </summary>
    internal void ShowHealth(int player, float health) => Bar(_barAsked, player, health);

    /// <summary>The same for tests and pictures, without an event: it shows while ShowHealth shows none for that player.</summary>
    internal void TryHealth(int player, float health) => Bar(_barTried, player, health);

    void Bar(float[] by, int player, float health)
    {
        if ((uint)player >= (uint)by.Length) return;
        by[player] = HealthLook.Shown(health) ? health : -1;
        float now = _barAsked[player] >= 0 ? _barAsked[player] : _barTried[player];
        if (now == _barOf[player]) return;                                 // the event says it in every frame
        _barOf[player] = now;
        (_health ??= new HealthBars(Party.Players)).Show(player, now);
    }

    /// <summary>Where the point this far over the roof of a car is in the picture, before the division by W. Null behind the camera and beyond the reach of the names.</summary>
    Vector4? Over(CarPhysics.CarState s, float roof, in Matrix viewProjection, float over = .5f)
    {
        if (Flat.Distance(s.Position, _car.State.Position) > NamesReach) return null;
        var p = Vector4.Transform(new Vector4(s.Position.X, s.Position.Y, s.Height + roof + over, 1), viewProjection);
        return p.W <= 0 ? null : p;
    }

    /// <summary>Into the picture of the world, under the names. The own car has no name and is close, where half a meter is far in the picture: its bar stands right on that point, lower.</summary>
    void DrawHealth(in Matrix viewProjection, Point picture)
    {
        if (_health is not { Any: true } bars) return;
        for (int n = 0; n < Party.Players; n++)
        {
            Vector4? p = !bars.Shows(n) ? null
                : n == Me ? Over(_car.State, _car.Values.RoofHeight, viewProjection, OverOwn)
                : _party?[n] != null && _others.TryGetValue(n, out var o) && o.Pose is { } s ? Over(s, _cars[o.Type].Values.RoofHeight, viewProjection) : null;
            bars.Place(n, p is { } at ? new((at.X / at.W + 1) / 2, (1 - at.Y / at.W) / 2) : null, n == Me);
        }
        bars.Draw(picture);
    }

    /// <summary>For tests: the bars of the last frame, see HealthBars.Shown.</summary>
    internal string HealthShown => _health is { Any: true } bars ? bars.Shown(_renderer.Picture) : "";       // without any, nothing of them is drawn or updated
}
