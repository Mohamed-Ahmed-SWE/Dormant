using Dormant.Audio;
using UnityEngine;

namespace Dormant.Enemies
{
    /// <summary>What a creature sounds like when its animation changes: the hounds growl, bark and howl, the drowned moan, the larvae screech.</summary>
    public sealed class CreatureVoice : MonoBehaviour
    {
        EnemyType _type; float _next, _nextCall; bool _boss; string _model = "";
        static float _packHowl;

        public static void Say(GameObject go, EnemyBrain brain, string state)
        {
            var v = go.GetComponent<CreatureVoice>();
            if (v == null)
            {
                v = go.AddComponent<CreatureVoice>();
                var sp = go.GetComponent<EnemySpawnPoint>(); v._type = sp != null ? sp.enemyType : EnemyType.DrownedAcolyte;
                var h = go.GetComponent<Combat.Health>(); v._boss = h != null && h.Max > 400;
                v._nextCall = Time.time + Random.Range(1f, 5f);
                var k = go.transform.Find(CreatureVisuals.VisualName + "/CreatureModel"); if (k != null && k.GetComponentInChildren<Animator>() != null) v._model = k.GetComponentInChildren<Animator>().runtimeAnimatorController != null ? k.GetComponentInChildren<Animator>().runtimeAnimatorController.name : "";
            }
            v.On(state);
        }

        void On(string state)
        {
            if (state != "Death" && Time.time < _next) return;
            Vector3 at = transform.position + Vector3.up; bool king = _model == "MountainKing"; float deep = _boss || king ? 0.78f : 1f;
            bool hound = !king && _type == EnemyType.BellHound, larva = !king && _type == EnemyType.CarapaceScavenger;
            switch (state)
            {
                case "Attack": GameAudio.PlayAt(king ? "Roar" : hound ? (Random.value < 0.5f ? "Bark" : "Growl") : larva ? "Screech" : "Moan", at, king ? 0.9f : 0.75f, 45f, deep); _next = Time.time + 0.9f; break;
                case "Hit": GameAudio.PlayAt(king ? "Growl" : hound ? "Yelp" : larva ? "Screech" : "Gasp", at, 0.6f, 35f, deep * (larva ? 1.2f : 1f)); _next = Time.time + 0.7f; break;
                case "Death": GameAudio.PlayAt(king ? "Roar" : hound ? "Yelp" : larva ? "Screech" : "Gasp", at, 0.85f, 45f, deep * 0.85f); GameAudio.PlayAt("BodyFall", at, 0.8f, 35f, deep); break;
                case "Run":
                    if (Time.time < _nextCall) break;
                    _nextCall = Time.time + Random.Range(9f, 16f);
                    if (hound && Time.time > _packHowl) { _packHowl = Time.time + 25f; GameAudio.PlayAt("Howl", at, 0.75f, 90f, deep); }
                    else GameAudio.PlayAt(king ? "Roar" : hound ? "Growl" : larva ? "Screech" : "Moan", at, 0.6f, 45f, deep);
                    break;
            }
        }
    }
}
