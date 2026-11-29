using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace LightMMORPG.VFX
{
    /// <summary>
    /// URP renderer feature (on PC_Renderer and Mobile_Renderer): asks for the camera depth + normals textures (a DepthNormals
    /// prepass before the opaques), so <c>LightMMORPG/ToonLit</c> can draw the fighters' inner contour lines (creases and
    /// contact folds) from them. It sets <c>_FighterLineInputs</c> = 1 while it runs; without it the shader draws no inner lines.
    /// </summary>
    public sealed class FighterLineInputs : ScriptableRendererFeature
    {
        private static readonly int ReadyId = Shader.PropertyToID("_FighterLineInputs");

        private sealed class RequestPass : ScriptableRenderPass
        {
            public RequestPass()
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingOpaques;
                ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
            }

            // Nothing to draw: the pass only exists so the renderer schedules the depth-normals prepass.
            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData) { }
        }

        private RequestPass _pass;

        public override void Create() => _pass = new RequestPass();

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            Shader.SetGlobalFloat(ReadyId, 1f);
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing) => Shader.SetGlobalFloat(ReadyId, 0f);
    }
}
