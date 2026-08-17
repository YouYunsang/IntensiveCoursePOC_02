using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// URP 우선 Material 생성과 색상 프로퍼티 차이를 한 곳에서 처리합니다.
    /// </summary>
    internal static class RuntimeMaterialUtility
    {
        private const string URP_LIT_SHADER = "Universal Render Pipeline/Lit";
        private const string URP_UNLIT_SHADER = "Universal Render Pipeline/Unlit";
        private const string STANDARD_SHADER = "Standard";
        private const string UNLIT_COLOR_SHADER = "Unlit/Color";
        private static readonly int BaseColorProperty = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProperty = Shader.PropertyToID("_Color");

        /// <summary>
        /// 현재 프로젝트의 Render Pipeline에서 사용할 수 있는 Lit Material을 생성합니다.
        /// </summary>
        public static Material CreateLitMaterial(string materialName)
        {
            Shader shader = Shader.Find(URP_LIT_SHADER);

            if (shader == null)
                shader = Shader.Find(STANDARD_SHADER);

            Material material = new Material(shader)
            {
                name = materialName
            };
            return material;
        }

        /// <summary>
        /// Grid 선과 바닥에 사용할 Unlit Material을 생성합니다.
        /// </summary>
        public static Material CreateUnlitMaterial(string materialName, Color color)
        {
            Shader shader = Shader.Find(URP_UNLIT_SHADER);

            if (shader == null)
                shader = Shader.Find(UNLIT_COLOR_SHADER);

            Material material = new Material(shader)
            {
                name = materialName
            };
            SetMaterialColor(material, color);
            return material;
        }

        /// <summary>
        /// URP와 Built-in 양쪽의 대표 색상 프로퍼티를 안전하게 설정합니다.
        /// </summary>
        public static void SetMaterialColor(Material material, Color color)
        {
            if (material == null)
                return;

            if (material.HasProperty(BaseColorProperty))
                material.SetColor(BaseColorProperty, color);

            if (material.HasProperty(ColorProperty))
                material.SetColor(ColorProperty, color);
        }

        /// <summary>
        /// MaterialPropertyBlock에 URP/Built-in 색상 값을 동시에 기록합니다.
        /// </summary>
        public static void SetPropertyBlockColor(MaterialPropertyBlock propertyBlock, Color color)
        {
            propertyBlock.SetColor(BaseColorProperty, color);
            propertyBlock.SetColor(ColorProperty, color);
        }
    }
}
