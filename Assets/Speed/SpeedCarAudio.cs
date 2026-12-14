using UnityEngine;

namespace SpeedGame
{
    [RequireComponent(typeof(SpeedCarController))]
    public sealed class SpeedCarAudio : MonoBehaviour
    {
        [SerializeField, Range(0, 1)] float volume = .8f;
        [SerializeField] AudioClip engine, road, brake, skid, impact;
        SpeedCarController car;
        Rigidbody body;
        AudioSource motor, tires, brakes, slide, bumps;
        float nextImpact;

        AudioSource Source(AudioClip clip)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            if (clip)
            {
                source.clip = clip;
                source.loop = true;
                source.volume = 0;
            }
            return source;
        }

        void Awake()
        {
            car = GetComponent<SpeedCarController>();
            body = GetComponent<Rigidbody>();
            motor = Source(engine);
            tires = Source(road);
            brakes = Source(brake);
            slide = Source(skid);
            bumps = Source(null);
        }

        void OnEnable()
        {
            motor.Play();
            tires.Play();
            brakes.Play();
            slide.Play();
        }

        void OnDisable()
        {
            motor.Stop();
            tires.Stop();
            brakes.Stop();
            slide.Stop();
            bumps.Stop();
        }

        void Mix(AudioSource source, float gain, float pitch)
        {
            float blend = 1 - Mathf.Exp(-14 * Time.deltaTime);
            source.volume = Mathf.Lerp(source.volume, volume * gain, blend);
            source.pitch = Mathf.Lerp(source.pitch, pitch, blend);
        }

        void LateUpdate()
        {
            Vector3 local = transform.InverseTransformDirection(body.velocity);
            float speed = new Vector2(local.x, local.z).magnitude;
            float cruise = Mathf.Clamp01(speed / 43);
            float load = car.Driving ? 1 : 0;
            float rolling = car.Grounded ? Mathf.InverseLerp(.3f, 12, speed) : 0;
            float slip = Mathf.InverseLerp(2.2f, 6, Mathf.Abs(local.x));
            Mix(motor, .095f + .17f * cruise + .18f * load, .72f + 1.55f * cruise + .29f * load);
            Mix(tires, rolling * (.09f + .16f * cruise), .74f + .55f * cruise);
            Mix(brakes, car.Braking ? .32f * rolling : 0, .72f + .37f * cruise);
            Mix(slide, rolling * slip * .33f, .86f + .21f * slip);
        }

        void OnCollisionEnter(Collision collision)
        {
            if (!enabled || !impact || Time.time < nextImpact || collision.contactCount == 0) return;
            float speed = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, collision.GetContact(0).normal));
            if (speed < 2) return;
            nextImpact = Time.time + .2f;
            bumps.PlayOneShot(impact, volume * Mathf.InverseLerp(1, 14, speed));
        }
    }
}
