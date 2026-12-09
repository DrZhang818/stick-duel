using UnityEngine;

namespace StickDuel.Combat
{
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class Hurtbox : MonoBehaviour
    {
        [SerializeField] private Combatant owner;
        [SerializeField] private HitRegion region;

        private Rigidbody2D _body;

        public Combatant Owner => owner;
        public HitRegion Region => region;
        public Rigidbody2D Body => _body;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
        }

        public void Configure(Combatant combatant, HitRegion hitRegion)
        {
            owner = combatant;
            region = hitRegion;
        }
    }
}
