using System;
using System.Linq;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace LocalMultiControl.Scripts.Runtime;

/// <summary>
/// Combat-scene helper node for party visibility (one per NCombatRoom):
///
/// 1. Backgrounded characters count as "remote players", whose HP/block state display only
///    animates in while hovered (NCreature.OnFocus/OnUnfocus) — so their defence was usually
///    invisible. When enabled (settings key "alwaysShowPartyStatus", default on), every local
///    character's state display is kept visible, including their pets (each Necrobinder's Osty).
///
/// 2. A soft low-alpha ring under the currently controlled character (settings key
///    "showActiveCharacterMarker", default on) marks who is active, replacing the switch
///    arrows that are now hidden by default. (The game's white hover rim lives in the Spine
///    scene shader, which the mod cannot reach from C#; the ring is the safe equivalent.)
/// </summary>
internal sealed partial class LocalPartyStatusNode : Node2D
{
    private const double RefreshIntervalSec = 0.4;
    private const float MarkerBaseRadius = 92f;
    private const float MarkerSquashY = 0.30f;

    private static readonly Color MarkerColor = new(1f, 0.84f, 0.42f);
    private static readonly FieldInfo? StateDisplayField = AccessTools.Field(typeof(NCreature), "_stateDisplay");

    private double _sinceRefresh = RefreshIntervalSec;
    private Vector2 _markerPosition;
    private float _markerRadius = MarkerBaseRadius;
    private bool _markerVisible;

    public override void _Ready()
    {
        ZIndex = -1;
    }

    public override void _Process(double delta)
    {
        _sinceRefresh += delta;
        if (_sinceRefresh < RefreshIntervalSec)
        {
            return;
        }

        _sinceRefresh = 0;
        try
        {
            RefreshPartyStatus();
            RefreshMarker();
        }
        catch (Exception exception)
        {
            LocalMultiControlLogger.Warn($"Party status refresh failed: {exception.Message}");
        }
    }

    private static bool IsActive(out RunState? runState)
    {
        runState = RunManager.Instance.DebugOnlyGetState();
        return LocalSelfCoopContext.IsEnabled
               && runState != null
               && runState.Players.Count > 1
               && CombatManager.Instance.IsInProgress;
    }

    private void RefreshPartyStatus()
    {
        if (!LocalModSettings.GetBool("alwaysShowPartyStatus", defaultValue: true) || !IsActive(out RunState? runState))
        {
            return;
        }

        foreach (Player player in runState!.Players)
        {
            if (player.Creature?.IsAlive != true || LocalContext.IsMe(player))
            {
                continue;
            }

            ShowStateDisplay(player.Creature);

            // Pets (e.g. each Necrobinder's Osty) count as "remote pets" too — hover-only HP.
            if (player.PlayerCombatState?.Pets is { } pets)
            {
                foreach (Creature pet in pets)
                {
                    if (pet.IsAlive)
                    {
                        ShowStateDisplay(pet);
                    }
                }
            }
        }
    }

    private static void ShowStateDisplay(Creature creature)
    {
        NCreature? creatureNode = NCombatRoom.Instance?.GetCreatureNode(creature);
        if (creatureNode == null)
        {
            return;
        }

        if (StateDisplayField?.GetValue(creatureNode) is not NCreatureStateDisplay stateDisplay)
        {
            return;
        }

        // Remote bars start hidden via HideImmediately, which only zeroes the alpha and leaves Visible = true,
        // so a transparent bar counts as hidden too.
        if (!stateDisplay.Visible || stateDisplay.Modulate.A < 0.05f)
        {
            stateDisplay.ZIndex = 1;
            stateDisplay.AnimateIn(HealthBarAnimMode.FromHidden);
        }
    }

    private void RefreshMarker()
    {
        bool wasVisible = _markerVisible;
        Vector2 previousPosition = _markerPosition;

        _markerVisible = false;
        if (LocalModSettings.GetBool("showActiveCharacterMarker", defaultValue: true) && IsActive(out RunState? runState))
        {
            ulong? activeId = LocalContext.NetId;
            Player? activePlayer = activeId.HasValue
                ? runState!.Players.FirstOrDefault((player) => player.NetId == activeId.Value)
                : null;
            NCreature? creatureNode = activePlayer?.Creature?.IsAlive == true
                ? NCombatRoom.Instance?.GetCreatureNode(activePlayer.Creature)
                : null;

            if (creatureNode != null)
            {
                Rect2 rect = creatureNode.GetGlobalRect();
                _markerPosition = new Vector2(rect.GetCenter().X, rect.End.Y - 14f);
                _markerRadius = Mathf.Clamp(rect.Size.X * 0.34f, 60f, 130f);
                _markerVisible = true;
            }
        }

        if (_markerVisible != wasVisible || _markerPosition != previousPosition)
        {
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (!_markerVisible)
        {
            return;
        }

        // Soft elliptical ring: three concentric arcs fading outward.
        DrawSetTransform(ToLocal(_markerPosition), 0f, new Vector2(1f, MarkerSquashY));
        DrawArc(Vector2.Zero, _markerRadius, 0f, Mathf.Tau, 64, MarkerColor with { A = 0.34f }, 5f, antialiased: true);
        DrawArc(Vector2.Zero, _markerRadius + 5f, 0f, Mathf.Tau, 64, MarkerColor with { A = 0.16f }, 4f, antialiased: true);
        DrawArc(Vector2.Zero, _markerRadius - 5f, 0f, Mathf.Tau, 64, MarkerColor with { A = 0.12f }, 3f, antialiased: true);
        DrawSetTransformMatrix(Transform2D.Identity);
    }
}

internal static class LocalPartyStatusRuntime
{
    private const string NodeName = "LocalPartyStatusNode";

    public static void OnCombatRoomReady(NCombatRoom room)
    {
        if (!LocalSelfCoopContext.IsEnabled)
        {
            return;
        }

        try
        {
            if (room.GetNodeOrNull<LocalPartyStatusNode>(NodeName) != null)
            {
                return;
            }

            room.AddChild(new LocalPartyStatusNode { Name = NodeName });
        }
        catch (Exception exception)
        {
            LocalMultiControlLogger.Warn($"Failed to attach party status node: {exception.Message}");
        }
    }
}
