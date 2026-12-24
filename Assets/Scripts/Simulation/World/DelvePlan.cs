using System.Collections.Generic;
using EmberCrpg.Domain.World;

namespace EmberCrpg.Simulation.World
{
    /// <summary>Which room of a generated delve holds the key and which one the Warden. Kept beside the
    /// generator so the "never locked behind its own door" promise is testable without a scene.</summary>
    public static class DelvePlan
    {
        public static int BossRoomId(GeneratedDungeonLayout layout) => layout.Rooms[layout.Rooms.Count - 1].Id;

        public static int KeyRoomId(GeneratedDungeonLayout layout)
        {
            int boss = BossRoomId(layout);
            var middle = new List<int>();
            foreach (var room in layout.Rooms)
                if (room.Id != layout.StartRoomId && room.Id != boss) middle.Add(room.Id);
            uint hash = unchecked((uint)layout.Seed * 2654435761u);
            return middle.Count > 0 ? middle[(int)(hash % (uint)middle.Count)] : layout.StartRoomId;
        }

        /// <summary>Rooms the player can walk to while every door into the boss room is still shut, and how many
        /// doors the shortest way there has.</summary>
        public static Dictionary<int, int> DoorsBeforeTheSeal(GeneratedDungeonLayout layout)
        {
            int boss = BossRoomId(layout);
            var doors = new Dictionary<int, int> { [layout.StartRoomId] = 0 };
            var open = new Queue<int>(doors.Keys);
            while (open.Count > 0)
            {
                int here = open.Dequeue();
                foreach (var door in layout.Doors)
                {
                    int next = door.FromRoomId == here ? door.ToRoomId : door.ToRoomId == here ? door.FromRoomId : boss;
                    if (next == boss || doors.ContainsKey(next)) continue;
                    doors[next] = doors[here] + 1;
                    open.Enqueue(next);
                }
            }
            return doors;
        }
    }
}
