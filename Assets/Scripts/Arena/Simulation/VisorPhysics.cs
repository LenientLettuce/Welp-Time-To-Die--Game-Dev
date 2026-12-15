using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("WelpTimeToDie.Arena.PlayMode.Tests")]

namespace WelpTimeToDie.RectanglePrototype
{
    // One isolated simulation per dungeon. Rebuild each step from the prediction snapshot
    // so scrubbing a preview cannot advance live physics or move another visor.
    internal sealed class VisorPhysics
    {
        Scene scene;
        PhysicsScene2D physics;
        Rigidbody2D body;
        CircleCollider2D shell;
        readonly List<BoxCollider2D> actors = new();

        void Initialize()
        {
            scene = SceneManager.CreateScene("Visor simulation", new CreateSceneParameters(LocalPhysicsMode.Physics2D));
            physics = scene.GetPhysicsScene2D();
            body = CreateBody("Detached visor", RigidbodyType2D.Dynamic);
            body.gravityScale = 0;
            body.sleepMode = RigidbodySleepMode2D.NeverSleep;
            shell = body.gameObject.AddComponent<CircleCollider2D>();
            shell.radius = .3f;
        }

        Rigidbody2D CreateBody(string name, RigidbodyType2D type)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = type;
            return rb;
        }

        internal bool Step(RectangleFighter visor, List<RectangleFighter> fighters, float gravity, float dt)
        {
            if (body == null) Initialize();
            int count = 0;
            foreach (var f in fighters)
            {
                if (!f.IsAlive || f.IsTurret || f.Concealed) continue;
                if (actors.Count == count)
                {
                    var actor = CreateBody("Fighter", RigidbodyType2D.Kinematic);
                    actors.Add(actor.gameObject.AddComponent<BoxCollider2D>());
                }
                var box = actors[count++];
                box.enabled = true;
                box.size = new Vector2(2 * f.HalfWidth, f.BodyHeight);
                box.attachedRigidbody.position = new Vector2(f.X, f.Y + f.BodyHeight * .5f);
            }
            for (int i = count; i < actors.Count; i++) actors[i].enabled = false;

            body.simulated = true;
            body.position = visor.VisorPosition;
            body.rotation = visor.VisorAngle;
            body.linearVelocity = visor.VisorVelocity;
            body.angularVelocity = visor.Facing * 504;
            body.AddForce(Vector2.down * gravity * body.mass);
            physics.Simulate(dt);
            visor.VisorPosition = body.position;
            visor.VisorAngle = body.rotation;
            visor.VisorVelocity = body.linearVelocity;
            bool contact = false;
            for (int i = 0; i < count; i++)
                if (shell.IsTouching(actors[i]) || shell.Distance(actors[i]).isOverlapped) contact = true;
            body.simulated = false;
            return contact;
        }

        internal void Release()
        {
            if (scene.IsValid() && scene.isLoaded && SceneManager.sceneCount > 1)
                SceneManager.UnloadSceneAsync(scene);
        }
    }
}
