using UnityEditor;
using UnityEngine;

namespace PhotoIdle.EditorTools
{
    /// <summary>
    /// Resources/Art 폴더에 넣은 도트 그림은 자동으로 도트용 설정(필터 없음, 압축 없음)으로 가져옵니다.
    /// 피벗과 PPU는 런타임의 Art 클래스가 정합니다.
    /// </summary>
    public class PixelArtImportSettings : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Art/")) return;

            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.filterMode = FilterMode.Point;
            ti.mipmapEnabled = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.alphaIsTransparency = true;
            ti.isReadable = true; // 바닥 위치(가장 아래 불투명 픽셀)를 계산하려고 읽습니다
        }
    }
}
