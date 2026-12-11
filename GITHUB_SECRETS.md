# GitHub Secrets Configuration

Configura estos secrets en tu repositorio: **Settings > Secrets and variables > Actions > New repository secret**

## 🔐 Secrets Requeridos

### Unity License (OBLIGATORIO)
```
Name: UNITY_LICENSE
Value: [Tu licencia Unity Personal/Pro/Enterprise en formato base64]
```
**Cómo obtenerlo:**
1. Unity Hub > Cuenta > Manage License
2. O en https://license.unity3d.com/
3. Descargar `.ulf` y convertir a base64:
   ```bash
   base64 -i Unity_lic.ulf -o license.b64
   cat license.b64
   ```

### Android Keystore (Para builds Android firmados)
```
Name: ANDROID_KEYSTORE_BASE64
Value: [Archivo .keystore o .jks en base64]
```
```bash
base64 -i release.keystore -o keystore.b64
```

```
Name: ANDROID_KEYSTORE_PASSWORD
Value: [Password del keystore]
```

```
Name: ANDROID_KEY_ALIAS
Value: [Alias de la key, ej: "release"]
```

```
Name: ANDROID_KEY_PASSWORD
Value: [Password de la key (puede ser igual al keystore)]
```

**Generar keystore:**
```bash
keytool -genkey -v -keystore release.keystore -alias release -keyalg RSA -keysize 2048 -validity 10000
```

### iOS (Opcional - para builds iOS)
```
Name: APPLE_DEVELOPER_CERTIFICATE
Value: [Certificado .p12 en base64]

Name: APPLE_DEVELOPER_CERTIFICATE_PASSWORD
Value: [Password del certificado]

Name: APPLE_PROVISIONING_PROFILE
Value: [Perfil .mobileprovision en base64]

Name: APP_STORE_CONNECT_API_KEY
Value: [API Key de App Store Connect en base64]
```

### Notifications (Opcional)
```
Name: DISCORD_WEBHOOK
Value: [URL del webhook de Discord para notificaciones]
```

```
Name: SLACK_WEBHOOK
Value: [URL del webhook de Slack]
```

## 🔧 Variables de Entorno (Opcional)

En **Settings > Variables > Actions**:

| Nombre | Valor | Descripción |
|--------|-------|-------------|
| `UNITY_VERSION` | `2022.3.21f1` | Versión Unity por defecto |
| `PROJECT_NAME` | `LA_Crimes_Clone` | Nombre del proyecto |
| `BUNDLE_ID` | `com.lacrimes.clone` | Bundle identifier |
| `MIN_IOS_VERSION` | `13.0` | iOS mínimo |
| `TARGET_ANDROID_SDK` | `34` | Android target SDK |

## 📱 Configuración por Plataforma

### Android - Google Play Console
1. Play Console > Setup > App signing > Export and upload key
2. Usar `ANDROID_KEYSTORE_BASE64` etc.
3. Para App Bundle (AAB): el workflow ya genera `.aab`

### iOS - App Store Connect
1. Certificados en Apple Developer Portal
2. Provisioning profiles para Distribution
3. API Key en App Store Connect > Users > Integrations

### WebGL - GitHub Pages
El workflow hace deploy automático a `gh-pages` branch.
Configurar en **Settings > Pages**: Source = Deploy from branch > `gh-pages` / `latest`

## 🛡️ Protección de Branches

En **Settings > Branches > Branch protection rules**:

### `main`
- [x] Require pull request reviews (1)
- [x] Require status checks to pass
  - `Lint & Test`
  - `Build Windows`
  - `Build Linux`
  - `Build macOS`
  - `Build Android`
  - `Build WebGL`
- [x] Require branches to be up to date
- [x] Include administrators

### `develop`
- [x] Require pull request reviews (1)
- [x] Require status checks to pass
  - `Lint & Test`

## 🚀 Uso del Workflow

### Build Automático (Push a main/develop)
```bash
git push origin main
# Trigger: lint + test + all platform builds
```

### Build Manual (Workflow Dispatch)
```bash
# En GitHub: Actions > Unity CI/CD > Run workflow
# Seleccionar: build_target, unity_version
```

### Release (Tag)
```bash
git tag v1.0.0
git push origin v1.0.0
# Trigger: todos los builds + crear Release en GitHub con artifacts
```

### PR Checks
```bash
# Cualquier PR a main/develop ejecuta: lint + test
```

## 📊 Artifacts Generados

Cada build sube artifacts (retención 30 días):

| Platform | Artifact Name | Contenido |
|----------|---------------|-----------|
| Windows | `LA_Crimes_Windows` | `.exe` + data folder |
| Linux | `LA_Crimes_Linux` | Ejecutable + data |
| macOS | `LA_Crimes_macOS` | `.app` bundle |
| Android | `LA_Crimes_Android_AAB` | `.aab` para Play Store |
| Android | `LA_Crimes_Android_APK` | `.apk` para sideload |
| WebGL | `LA_Crimes_WebGL` | Carpeta WebGL completa |

## 🐛 Troubleshooting

### Build falla con "License not valid"
- Verificar `UNITY_LICENSE` secret
- Asegurar que es Personal/Pro/Enterprise válida
- Formato: base64 sin newlines

### Android build falla "Keystore not found"
- Verificar `ANDROID_KEYSTORE_BASE64` + passwords
- Keystore debe ser RSA 2048+, validity 10000+ days

### iOS build falla "No signing certificate"
- Requiere macOS runner (GitHub hosted macOS)
- Certificados válidos en keychain

### WebGL "Memory error"
- Aumentar `INITIAL_MEMORY` en CIBuild.cs
- Usar compression Gzip/Brotli

### LFS "File too large"
```bash
git lfs install
git lfs track "*.psd" "*.fbx" "*.wav" "*.mp4"
git add .gitattributes
```

## 📝 Enlaces Útiles

- [game-ci/unity-builder](https://github.com/game-ci/unity-builder)
- [game-ci/unity-installer](https://github.com/game-ci/unity-installer)
- [game-ci/unity-test-runner](https://github.com/game-ci/unity-test-runner)
- [Unity Cloud Build Alternative](https://github.com/marketplace/actions/unity-builder)