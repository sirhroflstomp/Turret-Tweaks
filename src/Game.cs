using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace TurretTweaks
{
    /// <summary>
    /// Reflection handles into the game's code. Everything is found by name, so the plugin does not reference
    /// Assembly-CSharp, and a member that goes missing in an update only switches off the feature that needs it.
    /// </summary>
    internal static class Game
    {
        public static Type StationaryStateType;

        // EFT.Player
        public static MethodInfo GetRotationMultiplier;
        public static FieldInfo GetSensitivity;
        public static FieldInfo MouseSensitivityModifier;
        public static PropertyInfo CurrentManagedState;
        public static PropertyInfo IsYourPlayer;

        // EFT.MovementState, EFT.BaseMovementState, EFT.MovementContext
        public static MethodInfo ClampRotation;
        public static FieldInfo StateSensitivity;
        public static FieldInfo RotationSpeedClamp;
        public static FieldInfo StateContext;
        public static FieldInfo ContextPlayer;
        public static PropertyInfo ContextRotation;
        public static FieldInfo ContextYawLimit;
        public static FieldInfo ContextPitchLimit;
        public static FieldInfo ContextPitchTargetLimit;

        // EFT.StationaryPlayerState, EFT.Interactive.StationaryWeapon
        public static MethodInfo StationaryEnter;
        public static MethodInfo StationaryExit;
        public static FieldInfo StateWeapon;
        public static MethodInfo YawLimitGetter;
        public static MethodInfo PitchLimitGetter;
        public static PropertyInfo WeaponYawLimit;
        public static PropertyInfo WeaponPitchLimit;

        // EFT.Animations.ProceduralWeaponAnimation
        public static MethodInfo StationaryCamera;
        public static FieldInfo HandsContainer;
        public static FieldInfo CameraTransform;
        public static PropertyInfo IsAiming;

        // EFT.Player.FirearmController
        public static MethodInfo InitiateShot;
        public static int ShotPositionIndex = -1;
        public static int ShotDirectionIndex = -1;
        public static int AmmoIndex = -1;
        public static PropertyInfo PlayerHands;
        public static FieldInfo ControllerPlayer;

        // EFT.CameraControl.CameraManager
        public static PropertyInfo CameraInstance;
        public static MethodInfo SetFov;

        public static void Resolve()
        {
            Type player = AccessTools.TypeByName("EFT.Player");
            Type movementState = AccessTools.TypeByName("EFT.MovementState");
            Type baseState = AccessTools.TypeByName("EFT.BaseMovementState");
            Type context = AccessTools.TypeByName("EFT.MovementContext");
            Type stationaryState = AccessTools.TypeByName("EFT.StationaryPlayerState");
            Type weapon = AccessTools.TypeByName("EFT.Interactive.StationaryWeapon");
            Type animation = AccessTools.TypeByName("EFT.Animations.ProceduralWeaponAnimation");
            Type cameraManager = AccessTools.TypeByName("EFT.CameraControl.CameraManager");
            Type firearm = AccessTools.TypeByName("EFT.Player+FirearmController");

            StationaryStateType = stationaryState;

            GetRotationMultiplier = Need(Method(player, "GetRotationMultiplier"), "Player.GetRotationMultiplier");
            GetSensitivity = Need(Field(player, "GetSensitivity"), "Player.GetSensitivity");
            MouseSensitivityModifier = Need(Field(player, "_mouseSensitivityModifier"), "Player._mouseSensitivityModifier");
            CurrentManagedState = Need(Prop(player, "CurrentManagedState"), "Player.CurrentManagedState");
            IsYourPlayer = Prop(player, "IsYourPlayer");

            ClampRotation = Need(Method(movementState, "ClampRotation"), "MovementState.ClampRotation");
            StateContext = Field(movementState, "MovementContext");
            StateSensitivity = Need(Field(baseState, "StateSensitivity"), "BaseMovementState.StateSensitivity");
            RotationSpeedClamp = Need(Field(baseState, "RotationSpeedClamp"), "BaseMovementState.RotationSpeedClamp");
            ContextRotation = Prop(context, "Rotation");
            ContextYawLimit = Field(context, "_yawLimit");
            ContextPitchLimit = Field(context, "_pitchLimit");
            ContextPitchTargetLimit = Field(context, "_pitchTargetLimit");
            if (context != null && player != null)
                ContextPlayer = AccessTools.GetDeclaredFields(context).FirstOrDefault(f => f.FieldType == player);

            StationaryEnter = Need(Method(stationaryState, "Enter"), "StationaryPlayerState.Enter");
            StationaryExit = Need(Method(stationaryState, "Exit"), "StationaryPlayerState.Exit");
            StateWeapon = Field(stationaryState, "StationaryWeapon");
            YawLimitGetter = Need(Method(weapon, "get_YawLimit"), "StationaryWeapon.YawLimit");
            PitchLimitGetter = Need(Method(weapon, "get_PitchLimit"), "StationaryWeapon.PitchLimit");
            WeaponYawLimit = Prop(weapon, "YawLimit");
            WeaponPitchLimit = Prop(weapon, "PitchLimit");

            StationaryCamera = Need(Method(animation, "StationaryCamera"), "ProceduralWeaponAnimation.StationaryCamera");
            HandsContainer = Need(Field(animation, "HandsContainer"), "ProceduralWeaponAnimation.HandsContainer");
            CameraTransform = HandsContainer == null ? null : Field(HandsContainer.FieldType, "CameraTransform");
            IsAiming = Need(Prop(animation, "IsAiming"), "ProceduralWeaponAnimation.IsAiming");

            InitiateShot = Need(FindMethod(firearm, "InitiateShot"), "FirearmController.InitiateShot");
            if (InitiateShot != null)
            {
                ParameterInfo[] parameters = InitiateShot.GetParameters();
                ShotPositionIndex = ParameterIndex(parameters, "shotPosition", 0);
                ShotDirectionIndex = ParameterIndex(parameters, "shotDirection", 1);
                AmmoIndex = Array.FindIndex(parameters, p => p.Name == "ammo");
                if (AmmoIndex < 0 && parameters.Length > 1)
                    AmmoIndex = 1;
                Plugin.Log.LogInfo("InitiateShot found on " + InitiateShot.DeclaringType + " with " + parameters.Length +
                    " parameters, position at " + ShotPositionIndex + ", direction at " + ShotDirectionIndex);
            }
            ControllerPlayer = FindFieldOfType(firearm, player);
            PlayerHands = Prop(player, "HandsController");

            CameraInstance = Prop(cameraManager, "Instance");
            SetFov = Need(Method(cameraManager, "SetFov"), "CameraManager.SetFov");
        }

        private static T Need<T>(T member, string name) where T : class
        {
            if (member == null)
                Plugin.Log.LogWarning("Could not find " + name + "; the feature that uses it is disabled");
            return member;
        }

        // Also searches base classes, since the method may be declared above the type.
        private static MethodInfo FindMethod(Type type, string name)
        {
            for (Type t = type; t != null; t = t.BaseType)
            {
                MethodInfo method = AccessTools.GetDeclaredMethods(t).FirstOrDefault(m => m.Name == name && !m.IsAbstract);
                if (method != null)
                    return method;
            }
            return null;
        }

        private static FieldInfo FindFieldOfType(Type type, Type fieldType)
        {
            if (fieldType == null)
                return null;

            for (Type t = type; t != null; t = t.BaseType)
            {
                FieldInfo field = AccessTools.GetDeclaredFields(t).FirstOrDefault(f => !f.IsStatic && f.FieldType == fieldType);
                if (field != null)
                    return field;
            }
            return null;
        }

        // Finds a parameter by name, or the nth Vector3 if the name is not what we expect.
        private static int ParameterIndex(ParameterInfo[] parameters, string name, int vectorNumber)
        {
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].Name == name)
                    return i;
            }

            int seen = 0;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].ParameterType == typeof(Vector3) && seen++ == vectorNumber)
                    return i;
            }
            return -1;
        }

        private static MethodInfo Method(Type type, string name)
        {
            return type == null ? null : AccessTools.DeclaredMethod(type, name);
        }

        private static FieldInfo Field(Type type, string name)
        {
            return type == null ? null : AccessTools.Field(type, name);
        }

        private static PropertyInfo Prop(Type type, string name)
        {
            return type == null ? null : AccessTools.Property(type, name);
        }
    }
}
