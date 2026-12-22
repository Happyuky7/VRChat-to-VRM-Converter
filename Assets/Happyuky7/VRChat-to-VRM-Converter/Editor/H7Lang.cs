// Happyuky7 VRM Converter - localization (English / Español / 日本語)
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Happyuky7.VRChatToVRMConverter.Editor
{
    internal static class H7Lang
    {
        private const string Pref = "Happyuky7/VRChat-to-VRM-Converter/Language";
        public static readonly string[] Names = { "English", "Español", "日本語" };

        public static int Language
        {
            get
            {
                if (EditorPrefs.HasKey(Pref)) return EditorPrefs.GetInt(Pref);
                switch (Application.systemLanguage)
                {
                    case SystemLanguage.Spanish: return 1;
                    case SystemLanguage.Japanese: return 2;
                    default: return 0;
                }
            }
            set => EditorPrefs.SetInt(Pref, value);
        }

        public static string T(string key)
        {
            if (!Table.TryGetValue(key, out var v)) return key;
            var i = Language;
            if (i < 0 || i >= v.Length || string.IsNullOrEmpty(v[i])) i = 0;
            return v[i];
        }

        public static string F(string key, params object[] args)
        {
            try { return string.Format(T(key), args); }
            catch { return T(key); }
        }

        // key -> { en, es, ja }
        private static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>
        {
            ["title"] = new[] { "VRM Converter", "Conversor VRM", "VRM コンバーター" },
            ["accessory_offset"] = new[] { "Accessory position correction", "Corrección de posición de accesorios", "アクセサリーの位置補正" },
            ["add_accessory_offset"] = new[] { "Add accessory offset", "Añadir corrección de accesorio", "アクセサリー補正を追加" },
            ["bust_size_enabled"] = new[] { "Set bust size before export", "Ajustar tamaño del busto antes de exportar", "出力前に胸のサイズを設定" },
            ["bust_size"] = new[] { "Bust size (%)", "Tamaño del busto (%)", "胸のサイズ (%)" },
            ["bust_motion"] = new[] { "Bust movement (%)", "Movimiento del busto (%)", "胸の揺れ (%)" },
            ["bust_size_apply"] = new[] { "Apply detected bust shapes on export", "Aplicar formas de busto detectadas al exportar", "検出した胸のシェイプを出力時に適用" },
            ["bust_shapes_found"] = new[] { "Detected bust shapes: {0}", "Variantes de busto detectadas: {0}", "検出した胸のシェイプ: {0}" },
            ["bust_shapes_missing"] = new[] { "No breast/bust blendshapes found. Analyze the avatar or add a fixed blendshape manually.", "No se encontraron blendshapes breast/bust. Analiza el avatar o añade uno fijo manualmente.", "胸のブレンドシェイプがありません。アバターを解析するか手動で追加してください。" },
            ["glute_physics"] = new[] { "Glute physics", "Físicas de glúteos", "臀部の揺れ" },
            ["tab_avatar"] = new[] { "1. Avatar", "1. Avatar", "1. アバター" },
            ["tab_toggles"] = new[] { "2. Toggles", "2. Toggles", "2. トグル" },
            ["tab_face"] = new[] { "3. Face", "3. Cara", "3. 表情" },
            ["tab_look"] = new[] { "4. Shaders & physics", "4. Shaders y físicas", "4. シェーダー・揺れもの" },
            ["tab_export"] = new[] { "5. Export", "5. Exportar", "5. 出力" },

            ["intro"] = new[] {
                "Converts a VRChat / Booth avatar (VRC Avatar Descriptor + humanoid) into VRM 0.x and VRM 1.0 for VSeeFace, Warudo, VNyan, VTube Studio, etc. The source avatar is never modified: everything happens on a temporary copy.",
                "Convierte un avatar de VRChat / Booth (VRC Avatar Descriptor + humanoide) a VRM 0.x y VRM 1.0 para VSeeFace, Warudo, VNyan, VTube Studio, etc. El avatar original nunca se modifica: todo se hace sobre una copia temporal.",
                "VRChat / Booth のアバター（VRC Avatar Descriptor + Humanoid）を VSeeFace・Warudo・VNyan・VTube Studio などで使える VRM 0.x / VRM 1.0 に変換します。元のアバターは変更されず、一時コピーで処理します。" },
            ["source"] = new[] { "Source avatar", "Avatar fuente", "元アバター" },
            ["source_hint"] = new[] {
                "Drag the avatar root from the Hierarchy or a prefab from the Project window.",
                "Arrastra la raíz del avatar desde la Jerarquía o un prefab desde la ventana Project.",
                "ヒエラルキーのアバタールート、またはプロジェクトのプレハブをドラッグしてください。" },
            ["invalid_avatar"] = new[] {
                "This object needs a VRC Avatar Descriptor and a humanoid Animator.",
                "Este objeto necesita un VRC Avatar Descriptor y un Animator humanoide.",
                "VRC Avatar Descriptor と Humanoid の Animator が必要です。" },
            ["analyze"] = new[] { "Analyze avatar", "Analizar avatar", "アバターを解析" },
            ["analyze_help"] = new[] {
                "Analyzing builds a temporary copy (Modular Avatar / VRCFury / NDMF are applied, like when uploading) and detects meshes, toggles, visemes, blink, eyes, face tracking and physics.",
                "Analizar crea una copia temporal (se aplican Modular Avatar / VRCFury / NDMF, igual que al subir) y detecta mallas, toggles, visemas, parpadeo, ojos, face tracking y físicas.",
                "解析では一時コピーを作り（アップロード時と同様に Modular Avatar / VRCFury / NDMF を適用）、メッシュ・トグル・口パク・まばたき・目・フェイストラッキング・揺れものを検出します。" },
            ["not_analyzed"] = new[] { "Press \"Analyze avatar\" first.", "Pulsa primero \"Analizar avatar\".", "先に「アバターを解析」を押してください。" },
            ["summary"] = new[] { "Detected", "Detectado", "検出結果" },
            ["sum_meshes"] = new[] { "Meshes: {0} ({1} visible) · blendshapes: {2}", "Mallas: {0} ({1} visibles) · blendshapes: {2}", "メッシュ: {0}（表示 {1}）・ブレンドシェイプ: {2}" },
            ["sum_face"] = new[] { "Face mesh: {0}", "Malla de la cara: {0}", "顔メッシュ: {0}" },
            ["sum_visemes"] = new[] { "Mouth (A I U E O): {0}", "Boca (A I U E O): {0}", "口 (あいうえお): {0}" },
            ["sum_blink"] = new[] { "Blink: {0} · Left: {1} · Right: {2}", "Parpadeo: {0} · Izq: {1} · Der: {2}", "まばたき: {0}・左: {1}・右: {2}" },
            ["sum_eyes"] = new[] { "Eye movement: {0}", "Movimiento de ojos: {0}", "目の動き: {0}" },
            ["eyes_bones"] = new[] { "eye bones", "huesos de ojos", "目ボーン" },
            ["eyes_shapes"] = new[] { "blendshapes", "blendshapes", "ブレンドシェイプ" },
            ["eyes_none"] = new[] { "NOT FOUND (eyes will not move)", "NO ENCONTRADO (los ojos no se moverán)", "見つかりません（目は動きません）" },
            ["sum_arkit"] = new[] { "Face tracking (ARKit / Perfect Sync): {0}/52 shapes", "Face tracking (ARKit / Perfect Sync): {0}/52 shapes", "フェイストラッキング (ARKit / パーフェクトシンク): {0}/52" },
            ["sum_toggles"] = new[] { "Toggles found in the menu: {0} · face animations: {1}", "Toggles encontrados en el menú: {0} · animaciones de cara: {1}", "メニューのトグル: {0}・表情アニメ: {1}" },
            ["sum_phys"] = new[] { "PhysBones: {0} · bust: {1} · tail: {2}", "PhysBones: {0} · busto: {1} · cola: {2}", "PhysBone: {0}・胸: {1}・尻尾: {2}" },
            ["missing"] = new[] { "missing", "falta", "なし" },
            ["yes"] = new[] { "yes", "sí", "あり" },
            ["no"] = new[] { "no", "no", "なし" },

            ["toggles_help"] = new[] {
                "Each enabled toggle becomes a VRM expression called Outfit_<Name>. Visible by default: the expression HIDES it. Hidden by default: the expression SHOWS it. In VSeeFace / Warudo / VNyan assign them to hotkeys.",
                "Cada toggle activado se convierte en una expresión VRM llamada Outfit_<Nombre>. Visible por defecto: la expresión la OCULTA. Oculto por defecto: la expresión la MUESTRA. En VSeeFace / Warudo / VNyan asígnalas a teclas.",
                "有効なトグルは Outfit_<名前> という VRM 表情になります。初期表示: 表情で非表示。初期非表示: 表情で表示。VSeeFace / Warudo / VNyan でホットキーに割り当ててください。" },
            ["redetect"] = new[] { "Re-detect from menu", "Volver a detectar del menú", "メニューから再検出" },
            ["add_toggle"] = new[] { "Add empty toggle", "Añadir toggle vacío", "空のトグルを追加" },
            ["add_mesh"] = new[] { "Add mesh…", "Añadir malla…", "メッシュを追加…" },
            ["one_per_mesh"] = new[] { "Add one toggle per visible mesh", "Un toggle por cada malla visible", "表示メッシュごとにトグル追加" },
            ["default_visible"] = new[] { "Visible by default", "Visible por defecto", "初期表示" },
            ["meshes"] = new[] { "Meshes ({0})", "Mallas ({0})", "メッシュ ({0})" },
            ["no_toggles"] = new[] { "No toggles. Analyze the avatar or add them manually.", "Sin toggles. Analiza el avatar o añádelos a mano.", "トグルがありません。解析するか手動で追加してください。" },
            ["remove_shape_changers"] = new[] { "Remove Shape Changers of toggled clothes", "Quitar Shape Changers de la ropa con toggle", "トグル衣装の Shape Changer を削除" },
            ["remove_shape_changers_tip"] = new[] {
                "Modular Avatar Shape Changers delete or shrink the body under clothes. If a toggled garment keeps them, hiding it leaves holes in the body.",
                "Los Shape Changer de Modular Avatar borran o encogen el cuerpo bajo la ropa. Si una prenda con toggle los conserva, al ocultarla quedan agujeros en el cuerpo.",
                "Modular Avatar の Shape Changer は服の下の体を削除・縮小します。トグル衣装に残すと、非表示にした時に体に穴が開きます。" },

            ["face_help"] = new[] {
                "Mouth (A I U E O), blink and eyes are taken from the VRC Avatar Descriptor, with name-based fallback. Emotions use the face animations of the FX menu; choose another one if the automatic pick is wrong.",
                "La boca (A I U E O), el parpadeo y los ojos se toman del VRC Avatar Descriptor, con respaldo por nombre. Las emociones usan las animaciones de cara del FX; elige otra si la automática no es correcta.",
                "口・まばたき・目は VRC Avatar Descriptor から取得し、見つからない場合は名前で推定します。感情は FX の表情アニメから選びます。自動選択が違う場合は変更してください。" },
            ["auto"] = new[] { "(automatic)", "(automático)", "（自動）" },
            ["none_opt"] = new[] { "(none)", "(ninguna)", "（なし）" },
            ["perfect_sync"] = new[] { "Perfect Sync (52 ARKit expressions) when available", "Perfect Sync (52 expresiones ARKit) si el avatar las tiene", "パーフェクトシンク（ARKit 52）を作成（対応時）" },
            ["face_clips"] = new[] { "Export menu face animations as extra expressions (Face_*)", "Exportar las caras del menú como expresiones extra (Face_*)", "メニューの表情を追加表情として出力 (Face_*)" },
            ["preview_face"] = new[] { "Auto pick: {0}", "Elegida: {0}", "自動選択: {0}" },

            ["shaders"] = new[] { "Shaders → MToon", "Shaders → MToon", "シェーダー → MToon" },
            ["shaders_help"] = new[] {
                "lilToon, Poiyomi, UnityChanToon, Standard and Unlit are converted to MToon (the VRM toon shader) keeping texture, color, shadow color, normal map, emission, rim light, matcap and outline.",
                "lilToon, Poiyomi, UnityChanToon, Standard y Unlit se convierten a MToon (el shader toon de VRM) conservando textura, color, color de sombra, normal map, emisión, rim light, matcap y contorno.",
                "lilToon・Poiyomi・UnityChanToon・Standard・Unlit を MToon（VRM のトゥーンシェーダー）に変換し、テクスチャ・色・影色・ノーマル・発光・リム・マットキャップ・輪郭線を引き継ぎます。" },
            ["keep_outline"] = new[] { "Keep outlines", "Mantener contornos (outline)", "輪郭線を維持" },
            ["bake_lil"] = new[] { "Bake lilToon color layers (2nd/3rd, HSV) into the texture", "Hornear capas de color de lilToon (2ª/3ª, HSV) en la textura", "lilToon のカラー (2nd/3rd・HSV) をテクスチャに焼き込む" },
            ["transparency"] = new[] { "Transparent materials", "Materiales transparentes", "半透明マテリアル" },
            ["transp_keep"] = new[] { "Keep transparent", "Mantener transparentes", "半透明のまま" },
            ["transp_cutout"] = new[] { "Convert to cutout (fewer sorting bugs)", "Convertir a recorte (menos errores de orden)", "カットアウトに変換（描画順の不具合が減る）" },
            ["transp_auto"] = new[] { "Automatic: cutout, blend only for lenses / effects (recommended)", "Automático: recorte, semitransparente solo cristales / efectos (recomendado)", "自動：カットアウト、レンズ・エフェクトのみ半透明（推奨）" },
            ["remove_gimmicks"] = new[] { "Remove VRChat gimmicks (NadeSystem, GogoLoco, contact spheres, shadow effects...)", "Quitar gimmicks de VRChat (NadeSystem, GogoLoco, esferas de contacto, efectos de sombra...)", "VRChat ギミックを削除（NadeSystem、GogoLoco、コンタクト球、影エフェクト等）" },
            ["gimmicks_found"] = new[] { "Gimmick meshes detected: {0}", "Mallas de gimmicks detectadas: {0}", "検出したギミックメッシュ: {0}" },
            ["gimmick_tag"] = new[] { "VRChat gimmick: disabled by default (it does not work in VRM)", "Gimmick de VRChat: desactivado por defecto (no funciona en VRM)", "VRChat ギミック：既定で無効（VRM では動作しません）" },
            ["remove_objects"] = new[] { "Objects to remove from the VRM", "Objetos a quitar del VRM", "VRM から削除するオブジェクト" },
            ["remove_objects_help"] = new[] { "Meshes that should not be in the VRM at all (props, effects, extra outfits...).", "Mallas que no deben estar en el VRM (props, efectos, ropa extra...).", "VRM に含めないメッシュ（小物、エフェクト、追加衣装など）。" },
            ["add_remove_object"] = new[] { "Add object to remove", "Añadir objeto a quitar", "削除するオブジェクトを追加" },
            ["fixed_shapes"] = new[] { "Fixed blendshapes (body shape)", "Blendshapes fijos (forma del cuerpo)", "固定ブレンドシェイプ（体型）" },
            ["fixed_shapes_help"] = new[] { "Shape keys baked into the mesh (bust size, body type, shoe fix...). They stay at this value in every app.", "Shape keys que se aplican a la malla (tamaño de busto, tipo de cuerpo, ajuste de zapatos...). Quedan con ese valor en todas las apps.", "メッシュに焼き込むシェイプキー（胸の大きさ、体型、靴の補正など）。どのアプリでもこの値になります。" },
            ["add_fixed_shape"] = new[] { "Add blendshape", "Añadir blendshape", "ブレンドシェイプを追加" },
            ["no_bust_variant"] = new[] { "Also export a copy without bust physics (_NoBustPhysics)", "Exportar también una copia sin físicas de busto (_NoBustPhysics)", "胸の揺れなしのコピーも出力 (_NoBustPhysics)" },
            ["recommended"] = new[] { "Recommended settings", "Valores recomendados", "推奨設定" },
            ["recommended_tip"] = new[] { "Cutout transparency, gimmicks removed, physics fixed, no extra Face_* expressions.", "Transparencia en recorte, sin gimmicks, físicas corregidas, sin expresiones Face_* extra.", "カットアウト、ギミック削除、揺れもの補正、Face_* なし。" },
            ["shading"] = new[] { "Shading style", "Estilo de sombreado", "陰影のスタイル" },
            ["shading_soft"] = new[] { "Soft (like hand-made VTuber VRMs, recommended)", "Suave (como los VRM hechos a mano, recomendado)", "ソフト（手作り VTuber VRM 風、推奨）" },
            ["shading_faithful"] = new[] { "Faithful to the original shader (matcap, rim, hard shadows)", "Fiel al shader original (matcap, rim, sombras duras)", "元シェーダーに忠実（マットキャップ、リム、硬い影）" },
            ["physics"] = new[] { "Physics (PhysBone → VRM SpringBone)", "Físicas (PhysBone → VRM SpringBone)", "揺れもの (PhysBone → VRM SpringBone)" },
            ["fix_physics"] = new[] { "Fix converted physics (gravity ×20, skirts)", "Corregir físicas convertidas (gravedad ×20, faldas)", "変換後の揺れを補正（重力×20・スカート）" },
            ["bust"] = new[] { "Bust physics", "Físicas del busto", "胸の揺れ" },
            ["tail"] = new[] { "Tail physics", "Físicas de la cola", "尻尾の揺れ" },
            ["bust_natural"] = new[] { "Natural", "Natural", "自然" },
            ["bust_soft"] = new[] { "Soft (less bounce)", "Suave (rebota menos)", "控えめ" },
            ["bust_firm"] = new[] { "Firm (almost still)", "Firme (casi quieto)", "固め（ほぼ揺れない）" },
            ["off"] = new[] { "Off", "Desactivada", "オフ" },
            ["tail_converted"] = new[] { "As converted from PhysBone", "Como en el PhysBone", "PhysBone のまま" },
            ["tail_stable"] = new[] { "Stable (no drooping)", "Estable (no se cae)", "安定（垂れない）" },
            ["not_detected"] = new[] { "(not detected on this avatar)", "(no detectado en este avatar)", "（このアバターでは未検出）" },

            ["meta"] = new[] { "VRM information", "Información del VRM", "VRM 情報" },
            ["file_name"] = new[] { "File name", "Nombre del archivo", "ファイル名" },
            ["vrm_title"] = new[] { "Title", "Título", "タイトル" },
            ["author"] = new[] { "Author", "Autor", "作者" },
            ["version"] = new[] { "Version", "Versión", "バージョン" },
            ["license_help"] = new[] {
                "Respect the license of the original Booth avatar: most do not allow redistribution. These fields are saved inside the VRM.",
                "Respeta la licencia del avatar original de Booth: la mayoría no permite redistribuirlo. Estos datos se guardan dentro del VRM.",
                "元の Booth アバターの規約を守ってください（多くは再配布禁止です）。これらの情報は VRM に保存されます。" },
            ["allowed_user"] = new[] { "Who can use it", "Quién puede usarlo", "使用許可" },
            ["violent"] = new[] { "Violence", "Violencia", "暴力表現" },
            ["sexual"] = new[] { "Sexual content", "Contenido sexual", "性的表現" },
            ["commercial"] = new[] { "Commercial use", "Uso comercial", "商用利用" },
            ["license"] = new[] { "License", "Licencia", "ライセンス" },
            ["formats"] = new[] { "Formats", "Formatos", "出力形式" },
            ["vrm0"] = new[] { "VRM 0.x (VSeeFace, Warudo, VNyan, VTube Studio, 3tene…)", "VRM 0.x (VSeeFace, Warudo, VNyan, VTube Studio, 3tene…)", "VRM 0.x（VSeeFace・Warudo・VNyan・VTube Studio・3tene…）" },
            ["vrm1"] = new[] { "VRM 1.0 (migrated from the 0.x file)", "VRM 1.0 (migrado desde el 0.x)", "VRM 1.0（0.x から移行）" },
            ["vrm1_missing"] = new[] {
                "VRM 1.0 needs the UniVRM package com.vrmc.vrm (same version as the installed UniVRM). Without it only the VRM 0.x file is exported.",
                "VRM 1.0 necesita el paquete de UniVRM com.vrmc.vrm (misma versión que el UniVRM instalado). Sin él solo se exporta el VRM 0.x.",
                "VRM 1.0 には UniVRM の com.vrmc.vrm パッケージ（導入済み UniVRM と同じバージョン）が必要です。無い場合は VRM 0.x のみ出力します。" },
            ["vrm1_install"] = new[] { "Install com.vrmc.vrm {0}", "Instalar com.vrmc.vrm {0}", "com.vrmc.vrm {0} をインストール" },
            ["vrm1_ok"] = new[] { "VRM 1.0 package found.", "Paquete VRM 1.0 encontrado.", "VRM 1.0 パッケージあり。" },
            ["advanced"] = new[] { "Advanced", "Avanzado", "詳細" },
            ["bake_mode"] = new[] { "Build the copy with", "Construir la copia con", "コピーの構築方法" },
            ["bake_vrc"] = new[] { "VRChat upload pipeline (MA + VRCFury + NDMF)", "Pipeline de subida de VRChat (MA + VRCFury + NDMF)", "VRChat アップロード処理（MA + VRCFury + NDMF）" },
            ["bake_ndmf"] = new[] { "NDMF only (Modular Avatar)", "Solo NDMF (Modular Avatar)", "NDMF のみ（Modular Avatar）" },
            ["bake_none"] = new[] { "Nothing (avatar is already plain)", "Nada (el avatar ya es simple)", "なし（そのまま）" },
            ["skip_aao"] = new[] { "Skip Avatar Optimizer (keeps every blendshape)", "Omitir Avatar Optimizer (conserva todos los blendshapes)", "Avatar Optimizer を無効化（全ブレンドシェイプを保持）" },
            ["thumbnail"] = new[] { "Generate thumbnail from the face", "Generar miniatura de la cara", "顔からサムネイルを生成" },
            ["output"] = new[] { "Output folder", "Carpeta de salida", "出力フォルダ" },
            ["browse"] = new[] { "…", "…", "…" },
            ["export"] = new[] { "Export VRM", "Exportar VRM", "VRM を出力" },
            ["open_output"] = new[] { "Open output folder", "Abrir carpeta de salida", "出力フォルダを開く" },
            ["save_profile"] = new[] { "Settings are saved per avatar in {0}", "La configuración se guarda por avatar en {0}", "設定はアバターごとに {0} に保存されます" },
            ["working"] = new[] { "Converting…", "Convirtiendo…", "変換中…" },
            ["done"] = new[] { "Done", "Listo", "完了" },
            ["failed"] = new[] { "Conversion failed: {0}\n\nSee the Console for details.", "La conversión falló: {0}\n\nMira la Consola para más detalles.", "変換に失敗しました: {0}\n\n詳細はコンソールを確認してください。" },
            ["last_report"] = new[] { "Last export", "Última exportación", "前回の出力" },
            ["ok"] = new[] { "OK", "OK", "OK" },
            ["cancel"] = new[] { "Cancel", "Cancelar", "キャンセル" },
            ["open_github"] = new[] { "Open on GitHub", "Abrir en GitHub", "GitHub で開く" },
            ["redetect_confirm"] = new[] {
                "Replace the toggle list with the toggles detected now (Modular Avatar Menu Items / Object Toggles and the FX menu)? Toggles that keep the same meshes keep your name and settings.",
                "¿Reemplazar la lista por los toggles detectados ahora (Menu Item / Object Toggle de Modular Avatar y menú FX)? Los toggles con las mismas mallas conservan tu nombre y ajustes.",
                "今検出したトグル（Modular Avatar の Menu Item / Object Toggle と FX メニュー）でリストを置き換えますか？同じメッシュのトグルは名前と設定を保持します。" },
        };
    }
}
