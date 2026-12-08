using System;
using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class MissileController : MonoBehaviour
{
    [SerializeField] private FirstPersonController _firstPersonController;
    [SerializeField] private float steerRate = 120;
    [SerializeField] private float speed = 20;
    [SerializeField] private float lifetime = 6.5f;
    [SerializeField] private float guidanceDelay = 0.5f;
    [SerializeField] private GameObject explosionPrefab;
    
    [Header("Trail")]
    [SerializeField] private TrailRenderer trailRenderer;
    [SerializeField] private float trailLength = 10f;
    [SerializeField] private ParticleSystem smoke;
    [SerializeField] private Transform smokeHolder;
    
    [Header("Sounds")]
    [SerializeField] private AudioSource soundSource;
    [SerializeField] private AudioClip launchSound;
    [SerializeField] private AudioClip explosionSound;

    private Rigidbody _rb;
    private Vector3 LaserPoint => _firstPersonController.GetLaserPoint();
    private float _launchTime;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
    }

    private void Start()
    {
        if (_firstPersonController == null)
        {
            _firstPersonController = GameObject.FindWithTag("Player").GetComponent<FirstPersonController>();
        }
        smoke.transform.SetParent(null, true);
        soundSource.transform.SetParent(null, true);
    }

    private void OnEnable()
    {
        _rb.linearVelocity = Vector3.zero;
        _rb.angularVelocity = Vector3.zero;

        _launchTime = Time.time;
        trailRenderer.Clear(); // remove trail from previous deactivation, or else streak going from prior deactivation pos to new activation pos
        StartCoroutine(ScheduleExpire(lifetime));

        smoke.transform.SetPositionAndRotation(smokeHolder.position, smokeHolder.rotation);
        soundSource.transform.SetPositionAndRotation(smokeHolder.position, smokeHolder.rotation);

        smoke.Play();
        soundSource.PlayOneShot(launchSound);
    }

    private IEnumerator ScheduleExpire(float delay)
    {
        yield return new WaitForSeconds(delay);
        Explode(transform.position);
        Deactivate();
    }

    private void FixedUpdate()
    {
        Vector3 heading = transform.forward;
        
        if (Time.time - _launchTime > guidanceDelay)
            heading = Vector3.RotateTowards(heading, LaserPoint - _rb.position, GameMaster.Instance.RocketDifficulty * steerRate * Mathf.Deg2Rad * Time.fixedDeltaTime, 0f);

        _rb.MoveRotation(Quaternion.LookRotation(heading));

        var currentSpeed = GameMaster.Instance.RocketDifficulty * speed;
        _rb.linearVelocity = heading * currentSpeed;
        trailRenderer.time = trailLength / currentSpeed;
    }

    private void LateUpdate()
    {
        smoke.transform.SetPositionAndRotation(smokeHolder.position, smokeHolder.rotation);
        soundSource.transform.SetPositionAndRotation(smokeHolder.position, smokeHolder.rotation);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!_firstPersonController.CanHit(collision.gameObject)) return;

        if (gameObject.activeInHierarchy && collision.gameObject.CompareTag("Enemy"))
        {
            FindAnyObjectByType<HudController>().AddHit();
        }

        var contactPoint = collision.GetContact(0);
        Explode(contactPoint.point);

        Deactivate();
    }

    private void Explode(Vector3 explodePos) => Instantiate(explosionPrefab, explodePos, Quaternion.identity);
    
    private void Deactivate()
    {
        smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        soundSource.PlayOneShot(explosionSound);
        gameObject.SetActive(false);
    }
}
