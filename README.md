<<<<<<< HEAD
=======
<<<<<<< HEAD
# LA_Crimes_Clone2
=======
>>>>>>> 8a67926 (feat: initial LA Crimes Clone with CI/CD)
# LA Crimes Clone - Unity Project

[![Unity CI/CD](https://github.com/Airamdev/LA_Crimes_Clone/actions/workflows/unity-ci.yml/badge.svg)](https://github.com/Airamdev/LA_Crimes_Clone/actions/workflows/unity-ci.yml)
[![Release](https://img.shields.io/github/v/release/Airamdev/LA_Crimes_Clone?include_prereleases)](https://github.com/Airamdev/LA_Crimes_Clone/releases)
[![License](https://img.shields.io/github/license/Airamdev/LA_Crimes_Clone)](LICENSE)
[![Unity Version](https://img.shields.io/badge/Unity-2022.3%2B-000?logo=unity)](https://unity.com/)
[![Platform](https://img.shields.io/badge/Platform-Win%20%7C%20Linux%20%7C%20macOS%20%7C%20Android%20%7C%20WebGL-blue)](https://github.com/Airamdev/LA_Crimes_Clone/releases)

Un clon estilo **GTA 6 / Los Angeles Crimes** para móvil/PC desarrollado en Unity con C#.

## 🚀 Quick Start (GitHub Actions)

### Automated Builds
Cada push a `main`/`develop` ejecuta:
- ✅ Lint & Tests (EditMode + PlayMode)
- 🏗️ Builds: Windows, Linux, macOS, Android (AAB+APK), WebGL
- 📦 Artifacts disponibles 30 días

### Create Release
```bash
git tag v1.0.0
git push origin v1.0.0
```
Crea Release en GitHub con todos los binarios.

### Manual Build
[Actions → Unity CI/CD → Run workflow](https://github.com/Airamdev/LA_Crimes_Clone/actions/workflows/unity-ci.yml) → Seleccionar plataforma.

---

Un clon estilo **GTA 6 / Los Angeles Crimes** para móvil/PC desarrollado en Unity con C#.

## 🎮 Características Principales

### Core Systems
- **GameManager** - Singleton persistente, estados de juego, guardado/carga encriptado
- **InputManager** - Soporte teclado/ratón, gamepad, touch (móvil) con joysticks virtuales
- **SaveSystem** - Múltiples slots, auto-guardado, encriptación XOR, backup automático

### Player Controller
- Movimiento estilo GTA: caminar, correr, sprint, agacharse, tumbarse
- Transiciones suaves entre estados
- Cámara orbital con colisión
- Sistema de stamina
- Entrada/salida de vehículos animada

### Vehicle System
- **Coches**: Física arcade con torque, marchas, freno de mano, derrapes
- **Motos**: Balanceo, inclinación en curvas
- **Aeronaves**: Helicópteros (hover) y aviones (sustentación)
- **Barcos**: Flotabilidad, arrastre hidrodinámico
- Daños, explosiones, luces, sirenas, partículas

### Minimapa Oficial (GTA-style)
- Circular, rota con el jugador
- Blips por categorías (misiones, policía, tiendas, vehículos, etc.)
- GPS con ruta calculada via NavMesh
- Nombres de calles y zonas (Vinewood, Downtown, South Central, etc.)
- Zoom automático por velocidad

### Mission System
- Misiones principales, secundarias, "Strangers & Freaks"
- Objetivos: Ir a, Seguir, Matar, Destruir, Recoger, Entregar, Escoltar, Defender, Sobrevivir, Conducir, Carreras, Perder búsqueda
- Checkpoints automáticos
- Recompensas: dinero, respeto, desbloqueos
- Marcadores en mundo y minimapa

### HUD Completo
- Vida/Armadura con flash crítico
- Arma actual + munición + rueda de armas (slow-mo)
- Dinero con animación de cambio
- Nivel de búsqueda (estrellas parpadeantes)
- Notificaciones, subtítulos, prompts de misión
- HUD de vehículo: velocímetro, marcha, combustible, vida motor

### AI Systems
- **Peatones**: Wander, huida, manos arriba, combate, grupos, reacciones a atropellos
- **Tráfico**: Nodos de tráfico, semáforos, evitación obstáculos, spawn/despawn dinámico
- **Policía**: 6 niveles de búsqueda, persecución, helicópteros, SWAT, FBI, tanques, roadblocks

### World Systems
- **TimeOfDay**: Ciclo 24h configurable, posición sol/luna, skybox procedural, eventos programados
- **Weather**: Clear, Cloudy, Rain, Thunderstorm, Fog, Smog, Snow con transiciones suaves, efectos en gameplay (tracción, visibilidad)

### Audio
- Música adaptativa con crossfade (menú, gameplay, misión, persecución, buscado)
- Radio con estaciones, DJ, publicidad
- SFX pooled: armas, pasos por superficie, impactos por material, voces
- Motor, choques, bocinas, sirenas

## 📁 Estructura del Proyecto

```
Assets/
├── Scenes/
│   ├── MainMenu.unity
│   ├── Loading.unity
│   └── Gameplay.unity
├── Scripts/
│   ├── Core/           # GameManager, InputManager, SaveSystem, AudioManager, SceneInitializer
│   ├── Player/         # PlayerController, WeaponSystem, VehicleEntrySystem
│   ├── Vehicle/        # VehicleController
│   ├── UI/             # MinimapController, HUDController, MainMenuController
│   ├── Mission/        # MissionManager, MissionBase, Objectives
│   ├── AI/             # PedestrianController
│   ├── Systems/        # TrafficSystem, PoliceSystem, TimeOfDaySystem, WeatherSystem
│   └── Editor/         # ProjectSetup
├── Prefabs/
│   ├── Player/
│   ├── Vehicles/
│   ├── UI/
│   ├── Mission/
│   └── Environment/
├── Resources/
│   ├── Weapons/
│   ├── Vehicles/
│   ├── Missions/
│   ├── Audio/
│   └── UI/
├── Materials/
├── Textures/
├── Models/
├── Audio/
└── Settings/
```

## 🚀 Configuración Inicial

### 1. Abrir en Unity
- Unity 2022.3 LTS o superior
- Render Pipeline: Built-in o URP
- Input System Package requerido

### 2. Ejecutar Setup Automático
```
Menu: Tools > LA Crimes > Setup Project
```

Esto configura:
- Layers y Tags
- Physics settings
- Quality settings
- Player settings
- Crea escenas base
- Crea carpetas de assets

### 3. Configurar Input Actions
Crear `Assets/Settings/LA_Crimes_InputActions.inputactions` con:
- **Move** (Value<Vector2>) - WASD / Left Stick
- **Look** (Value<Vector2>) - Mouse / Right Stick
- **Sprint** (Button) - Shift / L3
- **Jump** (Button) - Space / A
- **Crouch** (Button) - Ctrl / B
- **Interact** (Button) - E / Y
- **Attack** (Button) - Mouse0 / RT
- **Aim** (Button) - Mouse1 / LT
- **Reload** (Button) - R / X
- **WeaponWheel** (Value<float>) - Tab / DPad
- **VehicleEnterExit** (Button) - F / Y
- **VehicleAccelerate** (Value<float>) - W / RT
- **VehicleBrake** (Value<float>) - S / LT
- **VehicleSteer** (Value<float>) - A/D / Left Stick X
- **VehicleHandbrake** (Button) - Space / RB
- **VehicleLook** (Value<Vector2>) - Mouse / Right Stick
- **Pause** (Button) - Escape / Start
- **Phone** (Button) - M / Back
- **Map** (Button) - N / DPad Down

Control Schemes: Keyboard&Mouse, Gamepad, Touch

### 4. Asignar Prefabs en GameManager
En la escena Gameplay, seleccionar GameManager y asignar:
- Player Prefab
- Minimap Prefab
- HUD Prefab
- Vehicle Prefabs (array)
- Pedestrian Prefabs (array)

### 5. Build NavMesh
En Gameplay scene:
1. Seleccionar NavMeshSurface
2. Configurar áreas: Walkable, Vehicle, Pedestrian
3. Click "Bake"

### 6. Configurar Vehicle Prefabs
Cada vehículo necesita:
- VehicleController script
- WheelColliders (4 para coches, 2 para motos)
- Wheel Meshes (hijos visuales)
- EntryPoints (transforms para cada asiento)
- DriverSeat, PassengerSeats
- AudioSource
- Rigidbody
- Colliders

### 7. Crear Map Texture para Minimapa
1. Render top-down del terreno (8000x8000 world units)
2. Asignar a MinimapController.MapTexture
3. Ajustar WorldMapCenter y WorldMapSize

## 🎯 Próximos Pasos de Desarrollo

### Prioridad Alta
- [ ] Modelos 3D: Player, Vehículos, Armas, Props
- [ ] Animaciones: Locomotion, combate, entrada/salida vehículos
- [ ] Texturas terreno: Calles, aceras, hierba, arena
- [ ] Buildings modulares para LA
- [ ] NavMesh obstacles en edificios

### Prioridad Media
- [ ] Sistema de cobertura
- [ ] Melee combat
- [ ] Sistema de búsqueda (police search circles)
- [ ] Activities: Carreras, Deathmatches, Golf, Tennis
- [ ] Tiendas: Ammu-Nation, LS Customs, Ropa, Tatuajes
- [ ] Propiedades: Safehouses, Garajes, Negocios

### Prioridad Baja
- [ ] Multiplayer (Netcode for GameObjects)
- [ ] Editor de misiones
- [ ] Replay system
- [ ] Photo mode
- [ ] Radio stations con música licenciada

## 📱 Build para Móvil

### Android
```
Build Settings:
- Target: Android
- Architecture: ARM64
- Graphics API: Vulkan, OpenGLES3
- Minimum API: 24 (Android 7.0)
- Target API: Latest
- Scripting Backend: IL2CPP
- Strip Engine Code: True
- Managed Stripping: High
```

### iOS
```
Build Settings:
- Target: iOS
- Architecture: ARM64
- Graphics API: Metal
- Minimum Version: 13.0
- Scripting Backend: IL2CPP
```

## 🔧 Optimización Móvil

1. **Quality Settings**: Low/Medium preset para móvil
2. **Texture Compression**: ASTC para Android, ASTC/PVRTC para iOS
3. **Mesh Compression**: Enabled
4. **Occlusion Culling**: Bake en Gameplay scene
5. **LODs**: En modelos de vehículos/edificios
6. **Object Pooling**: Para partículas, balas, peatones, vehículos
7. **GPU Instancing**: En materiales repetidos

## 🔧 CI/CD con GitHub Actions

### Workflow: `.github/workflows/unity-ci.yml`

| Job | Trigger | Plataformas |
|-----|---------|-------------|
| `lint-and-test` | Push, PR | EditMode + PlayMode tests |
| `build-windows` | Push, Tag, Manual | Windows 64-bit |
| `build-linux` | Push, Tag, Manual | Linux 64-bit |
| `build-macos` | Push, Tag, Manual | macOS Universal |
| `build-android` | Push, Tag, Manual | Android AAB + APK |
| `build-webgl` | Push, Tag, Manual | WebGL + GitHub Pages |
| `create-release` | Tag `v*` | GitHub Release con artifacts |

### Secrets Requeridos
Ver [`GITHUB_SECRETS.md`](GITHUB_SECRETS.md) para configuración completa:
- `UNITY_LICENSE` (obligatorio)
- `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASSWORD`
- `DISCORD_WEBHOOK` (opcional)

### Branch Protection
Configurar en Settings > Branches:
- `main`: Requiere PR review + CI passing
- `develop`: Requiere CI passing

### Artifacts
Cada build sube artifacts (retención 30 días):
- `LA_Crimes_Windows` - `.exe` + data
- `LA_Crimes_Linux` - Ejecutable + data
- `LA_Crimes_macOS` - `.app` bundle
- `LA_Crimes_Android_AAB` - Para Play Store
- `LA_Crimes_Android_APK` - Para sideload
- `LA_Crimes_WebGL` - Carpeta completa

---

## 📝 Licencia

Este es un proyecto educativo/clon para aprendizaje. No usar assets de GTA/LA Crimes originales.
Usar assets propios o de Unity Asset Store con licencia apropiada.

## 🤝 Contribuir

1. Fork del proyecto
2. Crear feature branch
3. Commit cambios
4. Push y Pull Request

## 📞 Soporte

Para dudas sobre la implementación:
- Revisar comentarios en código
- Unity Documentation: CharacterController, NavMesh, Input System
- GTA modding community para referencias de mecánicas

---

<<<<<<< HEAD
**Desarrollado con Unity 2022.3+ y C#**
=======
**Desarrollado con Unity 2022.3+ y C#**
>>>>>>> 399dad1 (feat: initial LA Crimes Clone with CI/CD)
>>>>>>> 8a67926 (feat: initial LA Crimes Clone with CI/CD)
