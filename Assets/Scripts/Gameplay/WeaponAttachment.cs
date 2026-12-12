using System;
using System.Collections.Generic;
using UnityEngine;

namespace TCT.Gameplay
{
    [DefaultExecutionOrder(100)]
    public sealed class WeaponAttachment : MonoBehaviour
    {
        [Serializable] private struct Socket { public Sprite sprite; public Vector2 grip, tip; }
        [SerializeField] private Socket[] sockets;
        [SerializeField] private Material strokeMaterial;
        private readonly Dictionary<Sprite, Socket> poses = new();
        private SpriteRenderer art;
        private ArenaFighter fighter;
        private Transform mount;
        private LineRenderer shaft, blade;
        private WeaponDefinition last;

        private void Awake()
        {
            art = GetComponent<SpriteRenderer>();
            fighter = GetComponentInParent<ArenaFighter>();
            foreach (var socket in sockets) poses[socket.sprite] = socket;
            mount = new GameObject("Weapon socket").transform;
            mount.SetParent(transform, false);
            shaft = Stroke("Shaft", new Color(0.32f,0.22f,0.16f),0.24f);
            shaft.positionCount = 2;
            shaft.SetPosition(0, Vector3.zero);
            shaft.SetPosition(1, Vector3.right * 1.32f);
            blade = Stroke("Edge", new Color(0.83f,0.87f,0.9f),0.22f);
            blade.endWidth = 0.015f;
        }

        private LineRenderer Stroke(string label, Color color, float width)
        {
            var part = new GameObject(label);
            part.transform.SetParent(mount,false);
            var line = part.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.sharedMaterial = strokeMaterial ? strokeMaterial : art.sharedMaterial;
            line.sortingLayerID = art.sortingLayerID;
            line.sortingOrder = art.sortingOrder + 1;
            line.startColor = line.endColor = color;
            line.startWidth = line.endWidth = width;
            line.numCornerVertices = 2;
            return line;
        }

        private void LateUpdate()
        {
            var weapon = fighter.VisibleWeapon;
            bool visible = weapon && weapon.bladeOutline.Length > 1 && art.sprite && poses.ContainsKey(art.sprite);
            mount.gameObject.SetActive(visible);
            if (!visible) return;
            if (last != weapon)
            {
                blade.positionCount = weapon.bladeOutline.Length;
                for (int i = 0; i < blade.positionCount; i++) blade.SetPosition(i, weapon.bladeOutline[i]);
                last = weapon;
            }
            Socket socket = poses[art.sprite];
            Vector2 grip = socket.grip, axis = socket.tip - grip;
            float sign = art.flipX ? -1f : 1f;
            mount.localPosition = new Vector3(grip.x * sign,grip.y,0);
            mount.localRotation = Quaternion.Euler(0,0,Mathf.Atan2(axis.y,axis.x * sign)*Mathf.Rad2Deg);
            mount.localScale = new Vector3(axis.magnitude, axis.magnitude * sign, 1f);
        }
    }
}
