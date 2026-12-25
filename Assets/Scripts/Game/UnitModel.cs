using Front.Core;
using UnityEngine;

namespace Front.Game
{
    /// <summary>One unit on the board: its parts, small movements and the look of damage.</summary>
    public sealed class UnitModel
    {
        /// <summary>With it a machine has the size of the houses and trees around: a tenth of a unit is one metre.</summary>
        public const float Size = 0.95f;
        private const float DroneHeight = 0.8f;
        /// <summary>Degrees a second. Heavy machines swing round slowly.</summary>
        private float TurnSpeed => unit.Type == UnitType.Infantry ? 300f : unit.Type == UnitType.Drone ? 220f : 130f;
        private const float HowitzerPitch = -32f;
        private const float RecoilLength = 0.11f;

        private readonly Unit unit;
        private readonly Material[] looks;
        private readonly IUnitArt art;
        private readonly BattleEffects effects;
        private readonly Transform hull;
        private readonly Transform turret;
        private readonly Transform barrel;
        private readonly Vector3 barrelRest;
        private readonly Vector3 turretRest;
        private readonly Transform[] rotors = new Transform[4];
        private readonly Renderer[] parts;
        private readonly GameObject wreck;
        private readonly GameObject body;
        private readonly GameObject supplies;
        private readonly Squad squad;
        private Health? shown;
        private ParticleSystem smoke;
        private readonly bool looksNorth;
        private Quaternion heading, aim = Quaternion.identity;
        private Vector3 lastPosition;
        private float recoil, fall, stride;
        private float elevation = HowitzerPitch;
        private float sinceShot = 100f, nextWisp;

        public Transform Root { get; }

        /// <param name="looks">Materials for an intact, a damaged and a destroyed unit.</param>
        /// <param name="tankArt">The detailed tank, if the scene has one.</param>
        /// <param name="howitzerArt">The detailed howitzer, if the scene has one.</param>
        /// <param name="soldierArt">The detailed soldiers, if the scene has them.</param>
        public UnitModel(UnitMeshes meshes, Material[] looks, TankArt tankArt, HowitzerArt howitzerArt, SoldierArt soldierArt, BattleEffects effects, Transform parent, Unit unit, bool looksNorth)
        {
            this.unit = unit;
            this.looks = looks;
            this.effects = effects;
            Root = new GameObject($"{unit.Side} {unit.Type} {unit.Id}").transform;
            Root.SetParent(parent, false);
            Root.localScale = Vector3.one * Size;
            hull = new GameObject("Hull").transform;
            hull.SetParent(Root, false);

            if (unit.Type == UnitType.Tank && tankArt != null && tankArt.IsReady)
            {
                art = tankArt;
                body = tankArt.AddHull(hull).gameObject;
                turret = tankArt.AddTurret(hull, out barrel);
                barrelRest = barrel.localPosition;
                turretRest = TankArt.Pivot;
            }
            else if (unit.Type == UnitType.Howitzer && howitzerArt != null && howitzerArt.IsReady)
            {
                art = howitzerArt;
                body = howitzerArt.AddCarriage(hull, out supplies).gameObject;
                turret = howitzerArt.AddGun(hull, out barrel);
                barrelRest = barrel.localPosition;
                turretRest = HowitzerArt.Pivot;
            }
            else if (unit.Type == UnitType.Infantry && soldierArt != null && soldierArt.IsReady)
            {
                art = soldierArt;
                squad = new Squad(soldierArt, effects, hull, unit.Id);
            }
            else
            {
                body = Part(meshes, UnitPart.Body, Vector3.zero)?.gameObject;
                wreck = Part(meshes, UnitPart.Wreck, Vector3.zero)?.gameObject;
                turretRest = unit.Type == UnitType.Tank ? UnitMeshes.TankTurret : UnitMeshes.HowitzerBarrel;
                turret = Part(meshes, UnitPart.Turret, turretRest);
            }
            if (unit.Type == UnitType.Drone)
            {
                for (int i = 0; i < rotors.Length; i++) rotors[i] = Part(meshes, UnitPart.Rotor, UnitMeshes.RotorPlace(i));
            }
            parts = hull.GetComponentsInChildren<Renderer>(true);
            this.looksNorth = looksNorth;
            FaceEnemy();
            Root.rotation = heading;
        }

        public static Vector3 StandingPoint(Unit unit)
        {
            Vector3 ground = BoardView.Surface(unit.Position);
            if (unit.IsGround) return ground;
            return ground + Vector3.up * (unit.IsAlive ? DroneHeight : 0.07f);
        }

        public void FaceEnemy()
        {
            heading = Quaternion.Euler(0f, looksNorth ? 0f : 180f, 0f);
            aim = Quaternion.identity;
        }

        /// <summary>Turns the whole unit, as before a move.</summary>
        public void Face(Vector3 point)
        {
            if (!TryDirection(point, out Vector3 direction)) return;
            heading = Quaternion.LookRotation(direction);
            aim = Quaternion.identity;
        }

        /// <summary>Points the weapon. A tank turns only its turret.</summary>
        public void Aim(Vector3 point)
        {
            if (!TryDirection(point, out Vector3 direction)) return;
            if (unit.Type == UnitType.Tank) aim = Quaternion.Inverse(heading) * Quaternion.LookRotation(direction);
            else heading = Quaternion.LookRotation(direction);
        }

        /// <summary>A howitzer turns to the target and raises the barrel: the farther, the higher.</summary>
        public void Lay(Vector3 point)
        {
            Aim(point);
            elevation = -Mathf.Lerp(24f, 46f, Mathf.InverseLerp(6f, 27f, Vector3.Distance(point, Root.position)));
        }

        public void Fire()
        {
            recoil = 1f;
            sinceShot = 0f;
            nextWisp = 0.25f;
            // The shot goes off now, so the weapon must already point the right way.
            Root.rotation = heading;
            if (squad != null)
            {
                squad.Fire();
                return;
            }
            if (unit.Type == UnitType.Tank) turret.localRotation = aim;
            Vector3 muzzle = unit.Type == UnitType.Tank ? turret.TransformPoint(art != null ? TankArt.Muzzle : new Vector3(0f, 0.075f, 0.66f))
                : unit.Type == UnitType.Howitzer ? turret.TransformPoint(art != null ? HowitzerArt.Muzzle : new Vector3(0f, 0.025f, 0.62f))
                : Root.TransformPoint(0f, 0.25f, 0.4f);
            Vector3 along = unit.Type == UnitType.Infantry ? Root.forward : turret.forward;
            if (unit.Type == UnitType.Howitzer) effects.HowitzerShot(muzzle, along);
            else if (unit.Type == UnitType.Tank) effects.TankShot(muzzle, along);
            else effects.Muzzle(muzzle, along, 0.35f);
        }

        public void ShowHealth(Health health)
        {
            if (shown == health) return;
            bool dead = health == Health.Destroyed;
            if (dead && shown != null && unit.Type == UnitType.Drone) fall = DroneHeight / Size;
            squad?.Lose(health == Health.Intact ? 0 : dead ? SoldierArt.SquadSize : 1, shown == null);
            shown = health;
            int wear = health == Health.Intact ? 0 : dead ? 2 : 1;
            foreach (Renderer part in parts) part.sharedMaterial = art != null ? art.Look(part, unit.Side, wear) : looks[wear];
            if (wreck != null)
            {
                body.SetActive(!dead);
                wreck.SetActive(dead);
            }

            if (smoke != null) Object.Destroy(smoke.gameObject);
            smoke = null;
            if (health == Health.Intact || unit.Type == UnitType.Infantry) return;
            smoke = effects.Column(Root, dead);
            smoke.transform.localPosition = Vector3.up * (unit.Type == UnitType.Drone ? 0.03f : 0.22f);
        }

        /// <summary>Everything that moves by itself. The position on the board is set from outside.</summary>
        public void Tick(float time, float deltaTime)
        {
            if (!Root.gameObject.activeInHierarchy) return;
            bool dead = shown == Health.Destroyed;
            Vector3 step = Root.position - lastPosition;
            lastPosition = Root.position;
            step.y = 0f;
            float speed = deltaTime > 0f && step.sqrMagnitude < 0.25f ? step.magnitude / deltaTime : 0f;

            Root.rotation = Quaternion.RotateTowards(Root.rotation, heading, TurnSpeed * deltaTime);
            sinceShot += deltaTime;
            recoil = Mathf.MoveTowards(recoil, 0f, deltaTime * 3f);
            Quaternion lean = Quaternion.identity;
            Vector3 shift = Vector3.zero;
            switch (unit.Type)
            {
                case UnitType.Tank:
                    lean = Slope(0.28f);
                    Quaternion goal = dead ? Quaternion.Euler(9f, 38f, -14f) : aim;
                    turret.localRotation = Quaternion.RotateTowards(turret.localRotation, goal, TurnSpeed * deltaTime);
                    Vector3 kick = Vector3.back * 0.06f * recoil;
                    if (barrel != null) barrel.localPosition = barrelRest + kick;
                    turret.localPosition = turretRest + (dead ? new Vector3(0.05f, 0.01f, -0.05f) : barrel != null ? Vector3.zero : aim * kick);
                    shift = Vector3.back * 0.03f * recoil;
                    break;
                case UnitType.Howitzer:
                    // The carriage jumps on its spades and settles.
                    float rock = Mathf.Exp(-4.5f * sinceShot) * Mathf.Sin(21f * sinceShot) * 3f;
                    lean = Slope(0.25f) * (dead ? Quaternion.Euler(4f, 0f, -16f) : Quaternion.Euler(-rock, 0f, 0f));
                    shift = Vector3.back * 0.035f * Mathf.Exp(-5f * sinceShot);
                    Quaternion pitch = Quaternion.Euler(!dead ? elevation : barrel != null ? 1f : 14f, 0f, 0f);
                    turret.localRotation = Quaternion.RotateTowards(turret.localRotation, pitch, 200f * deltaTime);
                    if (barrel != null) barrel.localPosition = barrelRest + Vector3.back * RecoilLength * Recoil(sinceShot);
                    else turret.localPosition = turretRest + pitch * Vector3.back * 0.13f * recoil;
                    if (supplies != null) supplies.SetActive(speed < 0.05f);
                    if (!dead && barrel != null && sinceShot > nextWisp && sinceShot < 1.8f)
                    {
                        nextWisp = sinceShot + 0.07f;
                        effects.Wisp(turret.TransformPoint(HowitzerArt.Muzzle + Vector3.back * RecoilLength * Recoil(sinceShot)), turret.forward);
                    }
                    break;
                case UnitType.CommandPost:
                    lean = dead ? Quaternion.Euler(6f, 0f, 9f) : Quaternion.identity;
                    hull.localScale = dead ? new Vector3(1.05f, 0.45f, 1.05f) : Vector3.one;
                    break;
                case UnitType.Infantry when squad != null:
                    squad.Tick(speed, deltaTime);
                    break;
                case UnitType.Infantry:
                    stride = Mathf.MoveTowards(stride, speed > 0.1f ? 1f : 0f, deltaTime * 8f);
                    shift = Vector3.up * Mathf.Abs(Mathf.Sin(time * 14f)) * 0.03f * stride;
                    break;
                case UnitType.Drone:
                    fall = Mathf.Max(0f, fall - deltaTime * 2.4f);
                    if (dead) lean = Quaternion.Euler(18f, fall * 500f, 24f);
                    else lean = Quaternion.Euler(Mathf.Min(speed * 5f, 18f), 0f, Mathf.Sin(time * 1.7f + unit.Id) * 2.5f);
                    shift = Vector3.up * (dead ? fall : Mathf.Sin(time * 2.1f + unit.Id) * 0.025f);
                    for (int i = 0; i < rotors.Length; i++)
                    {
                        if (!dead) rotors[i].Rotate(0f, (i % 3 == 0 ? 1500f : -1500f) * deltaTime, 0f, Space.Self);
                    }
                    break;
            }
            hull.localRotation = lean;
            hull.localPosition = shift;
        }

        /// <summary>How far back the barrel is: thrown at once, held for a moment, then pushed forward slowly.</summary>
        private static float Recoil(float time) =>
            time < 0.07f ? time / 0.07f : 1f - Mathf.SmoothStep(0f, 1f, (time - 0.16f) / 1.1f);

        /// <summary>Machines follow the slope they stand on.</summary>
        private Quaternion Slope(float reach)
        {
            float Rise(Vector3 side)
            {
                Vector3 offset = Root.rotation * side * reach * Size;
                return BoardView.OnSurface(Root.position + offset).y - BoardView.OnSurface(Root.position - offset).y;
            }
            float pitch = Mathf.Atan2(Rise(Vector3.forward), 2f * reach * Size) * Mathf.Rad2Deg;
            float roll = Mathf.Atan2(Rise(Vector3.right), 2f * reach * Size) * Mathf.Rad2Deg;
            return Quaternion.Euler(-Mathf.Clamp(pitch, -28f, 28f), 0f, Mathf.Clamp(roll, -28f, 28f));
        }

        private bool TryDirection(Vector3 point, out Vector3 direction)
        {
            direction = point - Root.position;
            direction.y = 0f;
            return direction.sqrMagnitude > 0.01f;
        }

        private Transform Part(UnitMeshes meshes, UnitPart part, Vector3 position)
        {
            Mesh mesh = meshes.Get(unit.Type, unit.Side, part);
            if (mesh == null) return null;
            var item = new GameObject(part.ToString(), typeof(MeshFilter), typeof(MeshRenderer));
            item.transform.SetParent(hull, false);
            item.transform.localPosition = position;
            item.GetComponent<MeshFilter>().sharedMesh = mesh;
            item.GetComponent<MeshRenderer>().sharedMaterial = looks[0];
            return item.transform;
        }
    }
}
