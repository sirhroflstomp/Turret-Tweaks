using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using UnityEngine;

namespace TurretTweaks
{
    /// <summary>A game field. The interop assemblies expose these as properties, so either is accepted.</summary>
    internal sealed class Member
    {
        private readonly PropertyInfo _property;
        private readonly FieldInfo _field;

        private Member(PropertyInfo property, FieldInfo field)
        {
            _property = property;
            _field = field;
        }

        public Type Type => _property != null ? _property.PropertyType : _field.FieldType;

        public object Get(object target) => _property != null ? _property.GetValue(target) : _field.GetValue(target);

        public void Set(object target, object value)
        {
            if (_property != null)
                _property.SetValue(target, value);
            else
                _field.SetValue(target, value);
        }

        // Searches base classes too, without the warnings AccessTools prints for a miss.
        public static Member Find(Type type, string name)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public |
                BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

            for (Type t = type; t != null; t = t.BaseType)
            {
                PropertyInfo property = t.GetProperty(name, flags);
                if (property != null && property.GetIndexParameters().Length == 0)
                    return new Member(property, null);

                FieldInfo field = t.GetField(name, flags);
                if (field != null)
                    return new Member(null, field);
            }
            return null;
        }
    }

    /// <summary>
    /// Handles into the game's code. Everything is found by name, so a member that goes missing in an update only
    /// switches off the feature that needs it. What is missing is written to the log.
    /// </summary>
    internal static class Game
    {
        // EFT.Player
        public static MethodInfo GetRotationMultiplier;
        public static Member GetSensitivity;
        public static Member MouseSensitivityModifier;
        public static Member CurrentManagedState;
        public static Member IsYourPlayer;
        public static Member PlayerHands;
        public static Member PlayerAnimation;

        // EFT.MovementState, EFT.BaseMovementState, EFT.MovementContext
        public static MethodInfo ClampRotation;
        public static Member StateSensitivity;
        public static Member RotationSpeedClamp;
        public static Member StateContext;
        public static Member ContextPlayer;
        public static Member ContextRotation;
        public static Member ContextYawLimit;
        public static Member ContextPitchLimit;
        public static Member ContextPitchTargetLimit;

        // EFT.StationaryPlayerState, EFT.Interactive.StationaryWeapon
        public static MethodInfo StationaryEnter;
        public static MethodInfo StationaryExit;
        public static Member StateWeapon;
        public static Member WeaponYawLimit;
        public static Member WeaponPitchLimit;

        // EFT.Animations.ProceduralWeaponAnimation
        public static MethodInfo StationaryCamera;
        public static Member HandsContainer;
        public static Member CameraTransform;
        public static Member IsAiming;

        // EFT.Player.FirearmController
        public static MethodInfo InitiateShot;
        public static int ShotPositionIndex = -1;
        public static int ShotDirectionIndex = -1;
        public static int AmmoIndex = -1;
        public static Member ControllerPlayer;

        public static void Resolve()
        {
            // Going through typeof makes sure the game's assembly is loaded before anything is looked up by name.
            Assembly game = typeof(EFT.Player).Assembly;

            Type player = typeof(EFT.Player);
            Type movementState = Find(game, "EFT.MovementState");
            Type baseState = Find(game, "EFT.BaseMovementState");
            Type context = Find(game, "EFT.MovementContext");
            Type stationaryState = Find(game, "EFT.StationaryPlayerState");
            Type weapon = Find(game, "EFT.Interactive.StationaryWeapon");
            Type animation = Find(game, "EFT.Animations.ProceduralWeaponAnimation");
            Type firearm = Find(game, "EFT.Player+FirearmController");

            GetRotationMultiplier = Method(player, "GetRotationMultiplier");
            GetSensitivity = Field(player, "GetSensitivity");
            MouseSensitivityModifier = Field(player, "_mouseSensitivityModifier");
            CurrentManagedState = Field(player, "CurrentManagedState");
            IsYourPlayer = Field(player, "IsYourPlayer");
            PlayerHands = Field(player, "HandsController");
            PlayerAnimation = Field(player, "ProceduralWeaponAnimation");

            ClampRotation = Method(movementState, "ClampRotation");
            StateContext = Field(movementState, "MovementContext");
            StateSensitivity = Field(baseState, "StateSensitivity");
            RotationSpeedClamp = Field(baseState, "RotationSpeedClamp");
            ContextRotation = Field(context, "Rotation");
            ContextYawLimit = Field(context, "_yawLimit");
            ContextPitchLimit = Field(context, "_pitchLimit");
            ContextPitchTargetLimit = Field(context, "_pitchTargetLimit");
            ContextPlayer = Field(context, "_player");

            StationaryEnter = Method(stationaryState, "Enter");
            StationaryExit = Method(stationaryState, "Exit");
            StateWeapon = Field(stationaryState, "StationaryWeapon");
            WeaponYawLimit = Field(weapon, "YawLimit");
            WeaponPitchLimit = Field(weapon, "PitchLimit");

            StationaryCamera = Method(animation, "StationaryCamera");
            HandsContainer = Field(animation, "HandsContainer");
            CameraTransform = HandsContainer == null ? null : Field(HandsContainer.Type, "CameraTransform");
            IsAiming = Field(animation, "IsAiming");

            InitiateShot = Method(firearm, "InitiateShot");
            if (InitiateShot != null)
            {
                ParameterInfo[] parameters = InitiateShot.GetParameters();
                ShotPositionIndex = Array.FindIndex(parameters, p => p.Name == "shotPosition");
                ShotDirectionIndex = Array.FindIndex(parameters, p => p.Name == "shotDirection");
                AmmoIndex = Array.FindIndex(parameters, p => p.Name == "ammo");
            }
            ControllerPlayer = Field(firearm, "_player");
        }

        /// <summary>Game objects get a new wrapper on each read, so compare what they point at.</summary>
        public static bool Same(object a, object b)
        {
            var x = a as Il2CppObjectBase;
            var y = b as Il2CppObjectBase;
            if (x != null && y != null)
                return x.Pointer == y.Pointer;
            return a != null && ReferenceEquals(a, b);
        }

        private static Type Find(Assembly game, string name)
        {
            Type type = game.GetType(name);
            if (type == null)
                Plugin.Logger.LogWarning("Could not find type " + name);
            return type;
        }

        private static Member Field(Type type, string name)
        {
            Member member = Member.Find(type, name);
            if (member == null && type != null)
                Plugin.Logger.LogWarning("Could not find " + type.Name + "." + name);
            return member;
        }

        private static MethodInfo Method(Type type, string name)
        {
            if (type == null)
                return null;

            MethodInfo method = null;
            for (Type t = type; t != null && method == null; t = t.BaseType)
            {
                // With overloads, the longest one is normally the one that does the work.
                method = AccessTools.GetDeclaredMethods(t)
                    .Where(m => m.Name == name && !m.IsAbstract)
                    .OrderByDescending(m => m.GetParameters().Length)
                    .FirstOrDefault();
            }

            if (method == null)
            {
                Plugin.Logger.LogWarning("Could not find " + type.Name + "." + name);
                return null;
            }

            return method;
        }
    }
}
