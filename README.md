# Happyuky7 VRChat to VRM Converter

A Unity Editor tool for converting a humanoid VRChat avatar into VRM 0.x or VRM 1.0 for VTuber software. It works on a temporary avatar copy and offers clothing toggles, expression mapping, MToon material conversion, body blendshape controls and SpringBone adjustments.

**Author and maintainer:** [Happyuky7](https://happyuky7.com)  
**Version:** 1.0.0  
**Unity:** 2022.3 LTS  
**Repository:** [Happyuky7/VRChat-to-VRM-Converter](https://github.com/Happyuky7/VRChat-to-VRM-Converter)

## Install

Import the release `.unitypackage` into a Unity project that already has the required dependencies, or copy `Assets/Happyuky7/VRChat-to-VRM-Converter` into the project's `Assets` folder. The package contains the converter code and documentation only. It does not contain any avatar or third-party dependency.

Required: VRChat SDK Avatars, UniVRM 0.x, VRM Converter for VRChat, and Modular Avatar/NDMF. VRCFury is needed when the avatar uses VRCFury components. VRM 1.0 export also needs the matching UniVRM VRM 1.0 package. Use compatible versions for your Unity project.

## Use

1. Open **Tools > Happyuky7 > VRChat to VRM Converter** and choose a humanoid avatar root with a VRC Avatar Descriptor.
2. Click **Analyze avatar**. Review detected meshes, toggles, face shapes and physics.
3. In **Shaders & physics**, choose MToon and transparency behavior, set the bust-size slider, inspect detected `breast`/`bust` blendshapes, and adjust bust, glute and tail physics. The same bust-size slider appears on **Export**.
4. Review the output name, author, license metadata and VRM format, then export. The default output folder is `VRM_Exports` outside Unity's `Assets` folder.

Settings are stored per avatar in `Assets/Happyuky7/VRChat-to-VRM-Converter/Profiles`. Build artifacts in `Work` are temporary and are not part of this repository. The converter never grants rights to an avatar or its textures; follow the source creator's license.

## Notes

- VRM 0.x cannot toggle GameObjects directly. Clothing toggles are exported as `Outfit_*` expressions that change material alpha.
- Shader and physics behavior depends on the source avatar. Inspect hair, lenses, clothing intersections and movement in your target VTuber app.
- Avatar-specific accessory offsets can be configured by transform path. They are not applied globally.
- The tool uses external packages at build time. Their licenses and authorship remain separate.

## License and contributors

The converter has a [source-available license](LICENSE.md): you may use it to make personal or commercial projects, but you may not resell or redistribute the converter itself without permission. It is not an OSI-approved open-source license. See [AUTHORS.md](AUTHORS.md) and [CONTRIBUTING.md](CONTRIBUTING.md).
