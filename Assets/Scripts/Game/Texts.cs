using System.Collections.Generic;
using Front.Core;
using Terrain = Front.Core.Terrain;

namespace Front.Game
{
    public static class Texts
    {
        public static string Name(UnitType type)
        {
            switch (type)
            {
                case UnitType.Infantry: return "Піхота";
                case UnitType.Tank: return "Танк";
                case UnitType.Howitzer: return "Гаубиця";
                case UnitType.Drone: return "Дрон";
                default: return "КП";
            }
        }

        /// <summary>Tells units of one type apart. The number stays with the unit for the whole match.</summary>
        public static string Name(GameState state, Unit unit)
        {
            List<Unit> same = state.Units.FindAll(u => u.Side == unit.Side && u.Type == unit.Type);
            return same.Count > 1 ? $"{Name(unit.Type)} {same.FindIndex(u => u.Id == unit.Id) + 1}" : Name(unit.Type);
        }

        public static string Name(Side side) => side == Side.A ? "Бурштинові" : "Сині";

        public static string Name(OrderType type, UnitType unit)
        {
            switch (type)
            {
                case OrderType.Move: return "Рух";
                case OrderType.Fire: return unit == UnitType.Howitzer ? "Удар" : "Постріл";
                case OrderType.Ambush: return "Засідка";
                case OrderType.Halt: return "Стій";
                default: return "Розвідка";
            }
        }

        public static string Explain(OrderType type, UnitType unit)
        {
            switch (type)
            {
                case OrderType.Move: return "Прокласти шлях будь-куди";
                case OrderType.Fire: return unit == UnitType.Howitzer ? "Снаряд у вказане місце" : "Стріляти після руху всіх";
                case OrderType.Ambush: return "Стояти й чекати ворога";
                default: return "Прилетіти й підсвітити";
            }
        }

        public static string Name(Terrain terrain)
        {
            switch (terrain)
            {
                case Terrain.Forest: return "Ліс";
                case Terrain.City: return "Місто";
                case Terrain.Ruins: return "Руїни";
                case Terrain.River: return "Вода";
                case Terrain.Bridge: return "Міст";
                case Terrain.Road: return "Дорога";
                case Terrain.Mountain: return "Гори";
                case Terrain.Village: return "Село";
                case Terrain.Highway: return "Траса";
                case Terrain.Swamp: return "Болото";
                case Terrain.Port: return "Порт";
                case Terrain.Quarry: return "Кар'єр";
                case Terrain.Base: return "База";
                default: return "Поле";
            }
        }

        public static string Level(int level) => level == 0 ? "" : $" · висота {level}";

        public static string ExplainLevel(int level) =>
            $"+{level} до огляду, танк стріляє поверх нижчого лісу" + (level >= Rules.HowitzerHighLevel ? ", гаубиця дістає на 1 далі" : "");

        public static string Explain(Terrain terrain)
        {
            switch (terrain)
            {
                case Terrain.Forest: return "Ховає піхоту, зупиняє прямий постріл. Танк не проїде";
                case Terrain.City:
                case Terrain.Village:
                case Terrain.Port: return "Захищає піхоту від одного влучання. Танк тут вразливий";
                case Terrain.Ruins: return "Захисту вже не дає";
                case Terrain.River: return "Прохідна лише мостом";
                case Terrain.Mountain: return "Непрохідні. Зупиняють прямий постріл, дрон перелітає";
                case Terrain.Bridge: return "Переправа. Для техніки рахується як дорога";
                case Terrain.Highway: return "Найшвидший шлях для техніки";
                case Terrain.Swamp: return "Техніка не пройде, піхота грузне";
                case Terrain.Quarry: return "Захищає піхоту від одного влучання";
                case Terrain.Base: return "Захищає піхоту від одного влучання. Для техніки рахується як дорога";
                case Terrain.Road: return "Техніка їде швидше, ніж полем";
                default: return "Відкрита місцевість без захисту";
            }
        }

        public static string Name(TurnStep step)
        {
            switch (step)
            {
                case TurnStep.SmokeAndEw: return "Дим і РЕБ";
                case TurnStep.Recon: return "Розвідка";
                case TurnStep.Movement: return "Рух";
                case TurnStep.DirectFire: return "Постріли";
                default: return "Артилерія";
            }
        }

        public static string Name(Cell cell) => $"{(char)('A' + cell.X)}{cell.Y + 1}";

        /// <summary>A place in words: its name, or how far it is from the nearest named one.</summary>
        public static string Where(GameState state, Cell cell)
        {
            if (state.Places.Count == 0) return Name(cell);
            Place near = state.Places[0];
            float nearest = float.MaxValue;
            foreach (Place place in state.Places)
            {
                float away = new UnityEngine.Vector2(place.Cell.X - cell.X, place.Cell.Y - cell.Y).magnitude;
                if (away >= nearest) continue;
                nearest = away;
                near = place;
            }
            if (nearest < 0.5f) return near.Name;
            float angle = UnityEngine.Mathf.Atan2(cell.X - near.Cell.X, cell.Y - near.Cell.Y) * UnityEngine.Mathf.Rad2Deg;
            string[] winds = { "пн", "пн-сх", "сх", "пд-сх", "пд", "пд-зх", "зх", "пн-зх" };
            return $"{near.Name}, {UnityEngine.Mathf.RoundToInt(nearest)} км {winds[UnityEngine.Mathf.RoundToInt(angle / 45f + 8f) % 8]}";
        }

        /// <summary>"1 хід", "3 ходи", "5 ходів".</summary>
        public static string Turns(int count)
        {
            int last = count % 10, teen = count % 100;
            if (last == 1 && teen != 11) return $"{count} хід";
            return last >= 2 && last <= 4 && (teen < 12 || teen > 14) ? $"{count} ходи" : $"{count} ходів";
        }

        public static string Describe(March march) => march.Turns == 1
            ? $"{UnityEngine.Mathf.RoundToInt(march.Length)} км, дійде цього ходу"
            : $"{UnityEngine.Mathf.RoundToInt(march.Length)} км, {Turns(march.Turns)}";

        public static string Hint(UnitType type)
        {
            switch (type)
            {
                case UnitType.Infantry: return "Близько 2 км за хід, пройде лісом і болотом. Стріляє на 1 км";
                case UnitType.Tank: return $"3 км полем або до 5 км трасою за хід. Стріляє на {Rules.TankFireRange} км, якщо бачить ціль";
                case UnitType.Howitzer: return $"Близько 2 км за хід або удар на {Rules.HowitzerMinRange}–{Rules.HowitzerMaxRange} км. Снаряд летить хід, а в підсвічене місце падає одразу";
                case UnitType.Drone: return $"Летить до {Rules.DroneRange} км і підсвічує місце, куди прилетів";
                default: return $"Витримує {Rules.CommandPostStrength - 1} влучання. Переїжджає на 1 км за хід, і тоді його бачить ворог";
            }
        }

        public static string Explain(OrderError error)
        {
            switch (error)
            {
                case OrderError.TooManyOrders: return $"Усі накази віддано ({Rules.OrdersPerTurn}). Щоб додати новий, скасуйте один";
                case OrderError.UnitPinned: return "Піхота притиснута вогнем і цього ходу не рухається";
                case OrderError.OutOfReach: return "Туди не дістати";
                default: return "Цей наказ недоступний";
            }
        }
    }
}
