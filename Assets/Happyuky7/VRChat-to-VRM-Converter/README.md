# Happyuky7 VRM Converter

## English quick start (v1.0.0)

Happyuky7 VRChat to VRM Converter turns a humanoid VRChat avatar into VRM 0.x or VRM 1.0. Open **Tools > Happyuky7 > VRChat to VRM Converter**, choose the avatar root, click **Analyze avatar**, review the detected toggles and face expressions, then export. The source avatar is processed as a temporary copy. Exports default to `VRM_Exports/` outside Unity's `Assets` folder.

The **4. Shaders & physics** and **5. Export** tabs both show a bust-size slider. Enable **Apply detected bust shapes on export** to use that percentage. It detects `breast` / `bust` / `oppai` / `boob` / `mune` / `胸` blendshape variants. Names containing `Small`, `Flat` or `Reduce` use the inverse value. Actual proportions depend on how the avatar author made the shapes. Individual fixed blendshapes can be adjusted separately. Bust physics has a separate movement slider (0 means no bust springs); glute and tail physics have separate settings. Glute springs require weighted glute bones.

Automatic transparency changes hair and clothing to cutout while retaining blending for lenses and effects. A parent clothing toggle includes visible child meshes; hidden children need their own explicit toggle. **Accessory position correction** applies a local X/Y/Z offset to a transform path for an individual avatar.

Requirements: Unity 2022.3, VRChat SDK Avatars, UniVRM and VRM Converter for VRChat. Modular Avatar / NDMF and VRCFury are used when the source avatar needs them. VRM 1.0 export additionally needs the matching `com.vrmc.vrm` package.

Website: [happyuky7.com](https://happyuky7.com). Planned GitHub repository and documentation: [Happyuky7/VRChat-to-VRM-Converter](https://github.com/Happyuky7/VRChat-to-VRM-Converter). Validate each new export visually and in motion; source shader and rig conventions vary. Respect the source avatar's license.

---

Convierte avatares de VRChat / Booth a **VRM 0.x** y **VRM 1.0** para VSeeFace, Warudo, VNyan, VTube Studio, 3tene, etc.
El avatar original nunca se modifica: todo se hace sobre una copia temporal.

Menú: **Tools > Happyuky7 > VRM Converter**, o clic derecho sobre el avatar en la Jerarquía > **Happyuky7 > Convert to VRM**.

## Requisitos (ya instalados en este proyecto)

- VRChat SDK Avatars, Modular Avatar / NDMF (VRCFury opcional)
- UniVRM 0.128.1 (`com.vrmc.univrm`, `com.vrmc.gltf`)
- VRM Converter for VRChat (Esperecyan, `jp.pokemori.vrm-converter-for-vrchat`)
- Para **VRM 1.0**: `com.vrmc.vrm` 0.128.1 (botón *Instalar* en la pestaña Exportar). Sin él solo se exporta VRM 0.x.

## Uso

1. **Avatar**: arrastra el avatar (raíz con VRC Avatar Descriptor) y pulsa **Analizar avatar**.
   Se construye una copia igual que al subir a VRChat (Modular Avatar + VRCFury + NDMF) y se detecta todo.
2. **Toggles**: se crean solos desde los toggles del menú FX. Puedes renombrarlos, marcar si se ven por defecto,
   añadir/quitar mallas, o crear uno por cada malla visible.
3. **Cara**: revisa qué blendshapes se usan para A I U E O, parpadeo y ojos; elige la animación de cada emoción
   (Joy, Angry, Sorrow, Fun, Surprised) si la automática no es la correcta.
4. **Shaders y físicas**: opciones de MToon y de las físicas del busto y de la cola.
5. **Exportar**: nombre, autor, licencia y formatos. Los archivos salen en `VRM_Exports/` (fuera de Assets).

La configuración de cada avatar se guarda en `Assets/Happyuky7/VRChat-to-VRM-Converter/Profiles/<avatar>.asset`,
así puedes volver a exportar con los mismos ajustes.

## Qué hace

| Parte | Cómo |
|---|---|
| Shaders | lilToon, Poiyomi, UnityChanToon, Standard y Unlit → **MToon**: textura, color, color de sombra, normal map, emisión, rim light, matcap (aditivo) y contorno. lilToon: hornea las capas de color 2ª/3ª y HSV con el baker del propio lilToon, y aplica la máscara de alfa. |
| Boca | Visemas del VRC Avatar Descriptor (aa, ih, ou, E, oh → A I U E O). Si faltan, por nombre; si tampoco, aproximados con blendshapes ARKit. |
| Ojos | Huesos de ojos con los límites del descriptor (o 10° si no tiene). Sin huesos: mirada por blendshapes (LookUp/Down/Left/Right o ARKit). |
| Parpadeo | Blink del descriptor (eyelids) o por nombre; Blink_L / Blink_R por nombre o ARKit. |
| Emociones | Animaciones de cara del menú FX (gestos) elegidas por nombre (smile/笑, angry/怒, sad/悲, relax/楽, surprise/驚) o a mano. |
| Perfect Sync | Si el avatar tiene ≥20 de los 52 blendshapes ARKit (o Unified Expressions), crea las 52 expresiones (EyeBlinkLeft, JawOpen…). |
| Caras extra | Cada animación de cara del menú se exporta como `Face_<nombre>` para asignarla a teclas. |
| Toggles | Cada toggle es la expresión `Outfit_<Nombre>`. Visible por defecto → la expresión la **oculta**; oculto por defecto → la **muestra**. Funciona con material propio + alfa del `_Color` (VRM no puede apagar objetos). |
| Físicas | PhysBone → VRM SpringBone. Corrige la gravedad ×20 del conversor y las faldas. Busto: Natural / Suave / Firme / Desactivado. Cola: como en el PhysBone / Estable / Desactivada. |
| Otros | T-pose forzada, miniatura del VRM desde la cara, sin partículas/luces/audio, se conservan todos los blendshapes. |

## Notas

- Respeta la licencia del avatar de Booth: la mayoría no permite redistribuir el modelo. Los campos de licencia
  se guardan dentro del VRM.
- *Quitar Shape Changers de la ropa con toggle* (activado por defecto): evita agujeros en el cuerpo al ocultar
  una prenda. Si una prenda visible deja ver el cuerpo a través, desactívalo para esa exportación.
- El paquete del conversor Esperecyan de este proyecto tiene cambios propios de DeltaFlair; este sistema
  no depende de ellos y rehace las físicas del busto y la cola con las opciones de la ventana.
- Archivos intermedios: `Assets/Happyuky7/VRChat-to-VRM-Converter/Work/<nombre>/` (se pueden borrar).

---
Happyuky7 VRM Converter © 2026 Happyuky7.
