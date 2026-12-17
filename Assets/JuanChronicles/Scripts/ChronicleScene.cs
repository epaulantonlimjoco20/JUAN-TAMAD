using UnityEngine;
using UnityEngine.InputSystem;

namespace AntingAnting
{
    public sealed class ChronicleScene : MonoBehaviour
    {
        public string location;
        public Camera view;
        public InputActionAsset controls;
        public TextAsset tuning, stageData;
        public JuanActor playerPrefab;
        public EnemyActor enemyPrefab;
        public PhysicsMaterial2D surface;
        public SpriteRenderer mapPlate;
        public StagePanorama panorama;
        public BoxCollider2D ground;
        public Sprite groundTile;
        public BoxCollider2D deck;
        public SpriteRenderer canoe;

        void Start() => ChronicleGame.Enter(this);
    }
}
