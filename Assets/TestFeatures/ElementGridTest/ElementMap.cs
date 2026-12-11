using UnityEngine;
using Random = Unity.Mathematics.Random;

namespace ElementGrid
{
    [CreateAssetMenu(menuName = "测试场/五属性棋盘地图")]
    public sealed class ElementMap : ScriptableObject
    {
        [SerializeField, HideInInspector] internal int width = 32, height = 24;
        [SerializeField, HideInInspector] internal Tile[] tiles;

        void OnEnable()
        {
            if (tiles == null || tiles.Length == 0) tiles = Generate(width, height, 1);
        }

        internal static Tile[] Generate(int width, int height, uint seed)
        {
            var random = Random.CreateFromIndex(seed == uint.MaxValue ? 0 : seed);
            var map = new Tile[width * height];
            for (int i = 0; i < map.Length; i++)
                for (int element = 0; element < 5; element++)
                    if (random.NextFloat() < (element == 0 || element == 2 ? 0.6f : 0.18f))
                        map[i].Set(element, random.NextInt(4, 41));
            return map;
        }
    }
}
