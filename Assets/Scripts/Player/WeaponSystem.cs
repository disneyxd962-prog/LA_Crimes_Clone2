using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Sistema de armas estilo GTA: recarga, disparo, retroceso, spread, daño, efectos.
/// </summary>
public class WeaponSystem : MonoBehaviour
{
    [Header("References")]
    public PlayerController Player;
    public Transform WeaponHolder;
    public Transform MuzzlePoint;
    public Camera PlayerCamera;
    public Animator Animator;

    [Header("Weapon Data")]
    public WeaponData CurrentWeapon;
    public List<WeaponData> AvailableWeapons = new List<WeaponData>();

    [Header("Shooting")]
    public LayerMask DamageMask;
    public float DefaultRange = 100f;
    public float HeadshotMultiplier = 2f;
    public float LimbMultiplier = 0.7f;

    [Header("Recoil")]
    public Vector2 RecoilMinMax = new Vector2(0.5f, 2f);
    public float RecoilRecoverySpeed = 5f;
    public AnimationCurve RecoilPattern;

    [Header("Spread")]
    public float BaseSpread = 1f;
    public float MaxSpread = 5f;
    public float SpreadIncreasePerShot = 0.5f;
    public float SpreadRecoverySpeed = 3f;

    [Header("Effects")]
    public GameObject MuzzleFlashPrefab;
    public GameObject HitEffectPrefab;
    public GameObject TracerPrefab;
    public AudioClip DryFireSound;

    [Header("Ammo UI")]
    public int ReserveAmmo = 0;

    // State
    private float _nextFireTime;
    private float _currentRecoil;
    private float _currentSpread;
    private bool _isReloading;
    private Coroutine _reloadRoutine;
    private GameObject _currentWeaponModel;
    private int _shotsFiredInBurst;

    private void Awake()
    {
        if (Player == null) Player = GetComponent<PlayerController>();
        if (PlayerCamera == null) PlayerCamera = Camera.main;
    }

    private void Start()
    {
        // Equip first weapon
        if (AvailableWeapons.Count > 0)
        {
            EquipWeapon(AvailableWeapons[0]);
        }
    }

    private void Update()
    {
        if (GameManager.Instance?.CurrentState != GameState.Playing) return;
        if (CurrentWeapon == null) return;

        HandleInput();
        UpdateRecoil();
        UpdateSpread();
    }

    private void HandleInput()
    {
        var input = InputManager.Instance;
        if (input == null) return;

        // Fire
        if (input.AttackHeld && Time.time >= _nextFireTime)
        {
            Fire();
        }

        // Reload
        if (input.ReloadPressed && !_isReloading && CurrentWeapon.Ammo < CurrentWeapon.MaxAmmo && ReserveAmmo > 0)
        {
            StartReload();
        }

        // Weapon switch (handled by WeaponWheel)
    }

    private void Fire()
    {
        if (_isReloading) return;
        if (CurrentWeapon.Ammo <= 0)
        {
            DryFire();
            return;
        }

        // Check fire rate
        float fireInterval = 1f / CurrentWeapon.FireRate;
        if (Time.time < _nextFireTime) return;
        _nextFireTime = Time.time + fireInterval;

        // Consume ammo
        CurrentWeapon.Ammo--;
        _shotsFiredInBurst++;

        // Calculate shot direction with spread
        Vector3 shootOrigin = MuzzlePoint != null ? MuzzlePoint.position : PlayerCamera.transform.position;
        Vector3 shootDirection = CalculateShotDirection();

        // Raycast
        if (Physics.Raycast(shootOrigin, shootDirection, out RaycastHit hit, CurrentWeapon.Range, DamageMask))
        {
            ProcessHit(hit, shootDirection);
            SpawnTracer(shootOrigin, hit.point);
        }
        else
        {
            SpawnTracer(shootOrigin, shootOrigin + shootDirection * CurrentWeapon.Range);
        }

        // Effects
        SpawnMuzzleFlash();
        PlayFireSound();
        ApplyRecoil();
        IncreaseSpread();

        // Camera shake
        if (GameManager.Instance.Settings.Vibration)
        {
            InputManager.Instance.TriggerVibration(0.3f, 0.5f, 0.1f);
        }

        // Animator
        Animator?.SetTrigger("Fire");
    }

    private Vector3 CalculateShotDirection()
    {
        Vector3 baseDirection = PlayerCamera.transform.forward;

        // Apply spread
        float spreadAngle = _currentSpread;
        Vector3 randomOffset = Random.insideUnitSphere * spreadAngle;
        Vector3 direction = (baseDirection + randomOffset).normalized;

        // Auto-aim assist
        if (GameManager.Instance.Settings.AutoAim && Player.IsAiming)
        {
            direction = ApplyAutoAim(direction, shootOrigin);
        }

        return direction;
    }

    private Vector3 ApplyAutoAim(Vector3 direction, Vector3 origin)
    {
        // Find targets in auto-aim cone
        Collider[] targets = Physics.OverlapSphere(origin, GameManager.Instance.Settings.AutoAimStrength * 10f, DamageMask);
        Transform bestTarget = null;
        float bestAngle = float.MaxValue;

        foreach (var target in targets)
        {
            if (target.transform == Player.transform) continue;

            Vector3 toTarget = (target.transform.position - origin).normalized;
            float angle = Vector3.Angle(direction, toTarget);

            if (angle < GameManager.Instance.Settings.AutoAimStrength * 15f && angle < bestAngle)
            {
                bestAngle = angle;
                bestTarget = target.transform;
            }
        }

        if (bestTarget != null)
        {
            Vector3 targetDir = (bestTarget.position - origin).normalized;
            return Vector3.Slerp(direction, targetDir, GameManager.Instance.Settings.AutoAimStrength);
        }

        return direction;
    }

    private void ProcessHit(RaycastHit hit, Vector3 direction)
    {
        // Spawn hit effect
        if (HitEffectPrefab != null)
        {
            GameObject effect = Instantiate(HitEffectPrefab, hit.point, Quaternion.LookRotation(hit.normal));
            Destroy(effect, 2f);
        }

        // Damage
        var health = hit.transform.GetComponent<HealthSystem>();
        if (health != null)
        {
            float damage = CurrentWeapon.Damage;

            // Hit location multiplier
            if (hit.transform.name.Contains("Head") || hit.transform.name.Contains("head"))
            {
                damage *= HeadshotMultiplier;
            }
            else if (hit.transform.name.Contains("Limb") || hit.transform.name.Contains("Arm") || hit.transform.name.Contains("Leg"))
            {
                damage *= LimbMultiplier;
            }

            health.TakeDamage(damage, Player.gameObject);

            // Hit marker
            HUDController.Instance?.ShowNotification("Hit!", 0.5f);
        }

        // Vehicle damage
        var vehicle = hit.transform.GetComponent<VehicleController>();
        if (vehicle != null)
        {
            vehicle.TakeDamage(CurrentWeapon.Damage * 0.5f, hit.point, direction);
        }

        // Destructible
        var destructible = hit.transform.GetComponent<DestructibleObject>();
        if (destructible != null)
        {
            destructible.TakeDamage(CurrentWeapon.Damage);
        }
    }

    private void SpawnMuzzleFlash()
    {
        if (MuzzleFlashPrefab != null && MuzzlePoint != null)
        {
            GameObject flash = Instantiate(MuzzleFlashPrefab, MuzzlePoint.position, MuzzlePoint.rotation, MuzzlePoint);
            Destroy(flash, 0.1f);
        }
    }

    private void SpawnTracer(Vector3 start, Vector3 end)
    {
        if (TracerPrefab != null)
        {
            GameObject tracer = Instantiate(TracerPrefab, start, Quaternion.identity);
            var line = tracer.GetComponent<LineRenderer>();
            if (line != null)
            {
                line.SetPosition(0, start);
                line.SetPosition(1, end);
            }
            Destroy(tracer, 0.2f);
        }
    }

    private void PlayFireSound()
    {
        if (CurrentWeapon.FireSound != null && MuzzlePoint != null)
        {
            AudioSource.PlayClipAtPoint(CurrentWeapon.FireSound, MuzzlePoint.position);
        }
    }

    private void ApplyRecoil()
    {
        _currentRecoil = Mathf.Min(_currentRecoil + Random.Range(RecoilMinMax.x, RecoilMinMax.y), 10f);

        // Apply to camera
        if (PlayerCamera != null)
        {
            float recoilX = Random.Range(-_currentRecoil, _currentRecoil) * 0.5f;
            float recoilY = _currentRecoil * 0.5f;
            PlayerCamera.transform.Rotate(-recoilY, recoilX, 0);
        }
    }

    private void IncreaseSpread()
    {
        _currentSpread = Mathf.Min(_currentSpread + SpreadIncreasePerShot, MaxSpread);
    }

    private void UpdateRecoil()
    {
        if (_currentRecoil > 0)
        {
            _currentRecoil = Mathf.MoveTowards(_currentRecoil, 0, RecoilRecoverySpeed * Time.deltaTime);
        }
    }

    private void UpdateSpread()
    {
        if (_currentSpread > BaseSpread)
        {
            _currentSpread = Mathf.MoveTowards(_currentSpread, BaseSpread, SpreadRecoverySpeed * Time.deltaTime);
        }
    }

    private void DryFire()
    {
        _nextFireTime = Time.time + 0.2f;
        if (DryFireSound != null)
        {
            AudioSource.PlayClipAtPoint(DryFireSound, PlayerCamera.transform.position);
        }
        Animator?.SetTrigger("DryFire");
    }

    public void StartReload()
    {
        if (_isReloading) return;
        if (CurrentWeapon.Ammo >= CurrentWeapon.MaxAmmo) return;
        if (ReserveAmmo <= 0) return;

        _isReloading = true;
        _reloadRoutine = StartCoroutine(ReloadRoutine());
    }

    private IEnumerator ReloadRoutine()
    {
        Animator?.SetTrigger("Reload");

        // Play reload sound
        if (CurrentWeapon.ReloadSound != null && MuzzlePoint != null)
        {
            AudioSource.PlayClipAtPoint(CurrentWeapon.ReloadSound, MuzzlePoint.position);
        }

        // Wait for reload animation
        float reloadTime = 1f / CurrentWeapon.FireRate * 2f; // Approximate
        yield return new WaitForSeconds(reloadTime);

        // Calculate ammo needed
        int ammoNeeded = CurrentWeapon.MaxAmmo - CurrentWeapon.Ammo;
        int ammoToLoad = Mathf.Min(ammoNeeded, ReserveAmmo);

        CurrentWeapon.Ammo += ammoToLoad;
        ReserveAmmo -= ammoToLoad;

        _isReloading = false;
        _shotsFiredInBurst = 0;
    }

    public void EquipWeapon(WeaponData weapon)
    {
        if (weapon == null) return;

        // Destroy current model
        if (_currentWeaponModel != null)
        {
            Destroy(_currentWeaponModel);
        }

        CurrentWeapon = weapon;

        // Instantiate new model
        if (weapon.ModelPrefab != null && WeaponHolder != null)
        {
            _currentWeaponModel = Instantiate(weapon.ModelPrefab, WeaponHolder);
            _currentWeaponModel.transform.localPosition = Vector3.zero;
            _currentWeaponModel.transform.localRotation = Quaternion.identity;
        }

        // Reset state
        _currentRecoil = 0f;
        _currentSpread = BaseSpread;
        _isReloading = false;
        _shotsFiredInBurst = 0;

        // Update HUD
        HUDController.Instance?.UpdateWeapon(weapon);
    }

    public void AddWeapon(WeaponData weapon)
    {
        if (!AvailableWeapons.Contains(weapon))
        {
            AvailableWeapons.Add(weapon);
        }
    }

    public void RemoveWeapon(WeaponData weapon)
    {
        AvailableWeapons.Remove(weapon);
        if (CurrentWeapon == weapon && AvailableWeapons.Count > 0)
        {
            EquipWeapon(AvailableWeapons[0]);
        }
    }

    public void AddAmmo(WeaponType type, int amount)
    {
        ReserveAmmo += amount;
    }

    public void GiveWeapon(WeaponData weapon, int ammo = -1)
    {
        AddWeapon(weapon);
        if (ammo >= 0) weapon.Ammo = ammo;
        ReserveAmmo += weapon.MaxAmmo;
    }

    private void OnDrawGizmosSelected()
    {
        if (MuzzlePoint != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawRay(MuzzlePoint.position, MuzzlePoint.forward * CurrentWeapon?.Range ?? 100f);
        }
    }
}