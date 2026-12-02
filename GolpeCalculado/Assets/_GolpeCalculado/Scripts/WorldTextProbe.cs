using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GolpeCalculado
{
    // Só para os testes: desenha cada texto do mundo (TextMesh) com uma câmara própria, com e sem o texto,
    // e compara as imagens. Assim o teste vê o mesmo que o jogador e não depende do nome do shader.
    public static class WorldTextProbe
    {
        const int Width = 320, Height = 180;

        // Ângulos (volta, inclinação) em relação ao eixo do texto.
        static readonly Vector2[] Angles =
        {
            new Vector2(0, 0), new Vector2(50, 0), new Vector2(-50, 0), new Vector2(0, 35), new Vector2(0, -35), new Vector2(75, 0), new Vector2(-75, 0)
        };

        public static string Name(TextMesh t) => t.text.Replace("\n", " ") + " (" + (t.transform.parent != null ? t.transform.parent.name + "/" : "") + t.name + ")";

        public static TextMesh[] All() => Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        // Cópia virada para o outro lado: mesmo sítio, mesmo texto e mesmo aspeto, rodada 180°.
        public static bool HasReverse(TextMesh t, IEnumerable<TextMesh> all) => all.Any(o => o != t
            && Vector3.Distance(o.transform.position, t.transform.position) < .01f && Vector3.Dot(o.transform.forward, t.transform.forward) < -.999f
            && Vector3.Dot(o.transform.up, t.transform.up) > .999f && o.text == t.text && o.characterSize == t.characterSize && o.color == t.color);

        // Devolve os textos com problemas; lista vazia = todos legíveis pela frente, invisíveis por trás e tapados pelas paredes.
        public static List<string> Problems(IEnumerable<TextMesh> texts)
        {
            var problems = new List<string>();
            var holder = new GameObject("Câmara do teste dos textos");
            var cam = holder.AddComponent<Camera>();
            cam.enabled = false; cam.renderingPath = RenderingPath.Forward; cam.allowHDR = false; cam.allowMSAA = false;
            cam.nearClipPlane = .05f; cam.farClipPlane = 60; cam.fieldOfView = 60;
            var target = new RenderTexture(Width, Height, 24);
            var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            cam.targetTexture = target;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Parede do teste dos textos";
            Object.DestroyImmediate(wall.GetComponent<Collider>());
            wall.SetActive(false);

            foreach (var text in texts)
            {
                var renderer = text.GetComponent<Renderer>();
                if (!text.gameObject.activeInHierarchy || !renderer.enabled) { problems.Add("inativo, por verificar: " + Name(text)); continue; }
                Vector3 centre = renderer.bounds.center;
                float distance = Mathf.Max(1.2f, renderer.bounds.size.magnitude * .8f);

                Color32[] Shot()
                {
                    cam.Render();
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    RenderTexture.active = null;
                    return image.GetPixels32();
                }
                int Changed(Vector3 direction)
                {
                    holder.transform.SetPositionAndRotation(centre - direction * distance, Quaternion.LookRotation(direction, text.transform.up));
                    renderer.enabled = true; var with = Shot();
                    renderer.enabled = false; var without = Shot();
                    renderer.enabled = true;
                    int n = 0;
                    for (int i = 0; i < with.Length; i++)
                        if (Mathf.Abs(with[i].r - without[i].r) + Mathf.Abs(with[i].g - without[i].g) + Mathf.Abs(with[i].b - without[i].b) > 6) n++;
                    return n;
                }

                // Quem lê pela frente olha no sentido +Z do texto.
                if (Changed(text.transform.forward) < 50) problems.Add("não se lê pela frente: " + Name(text));
                int behind = Angles.Max(a => Changed(text.transform.rotation * Quaternion.Euler(a.y, a.x, 0) * Vector3.back));
                if (behind > 0) problems.Add("visível por trás (" + behind + " píxeis): " + Name(text));

                wall.transform.SetPositionAndRotation(centre - text.transform.forward * distance * .5f, text.transform.rotation);
                wall.transform.localScale = new Vector3(distance * 4, distance * 4, .1f);
                wall.SetActive(true);
                int through = Changed(text.transform.forward);
                wall.SetActive(false);
                if (through > 0) problems.Add("visível através de uma parede (" + through + " píxeis): " + Name(text));
            }

            cam.targetTexture = null;
            Object.DestroyImmediate(holder); Object.DestroyImmediate(wall);
            Object.DestroyImmediate(target); Object.DestroyImmediate(image);
            return problems;
        }
    }
}
