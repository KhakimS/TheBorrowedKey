using UnityEngine;
namespace BorrowedKey
{
    // An enemy appears here when the player first enters the room. Pick the enemy type in the Inspector.
    public sealed class SpawnPoint : MonoBehaviour
    {
        public EnemyKind kind;

#if UNITY_EDITOR
        // Spawn points have no sprite, so draw a coloured marker and the enemy name in the Scene view.
        void OnDrawGizmos()
        {
            Color c = kind == EnemyKind.Goblin ? new Color(.2f, 1f, .8f)
                    : kind == EnemyKind.Orc ? new Color(.45f, .9f, .3f)
                    : kind == EnemyKind.Archer ? new Color(1f, .8f, .2f)
                    : kind == EnemyKind.Necromancer || kind == EnemyKind.CastleNecromancer ? new Color(.8f, .4f, 1f)
                    : new Color(1f, .42f, .36f);
            float radius = kind == EnemyKind.Goblin ? .2f : kind == EnemyKind.Orc ? .34f : kind == EnemyKind.Necromancer || kind == EnemyKind.DarkKing ? .46f : .25f;
            Gizmos.color = c;
            Gizmos.DrawWireSphere(transform.position, radius);
            Gizmos.DrawSphere(transform.position, .07f);
            var style = new GUIStyle(UnityEditor.EditorStyles.boldLabel) { normal = { textColor = c } };
            UnityEditor.Handles.Label(transform.position + Vector3.up * (radius + .35f), kind.ToString(), style);
        }
#endif
    }
}
