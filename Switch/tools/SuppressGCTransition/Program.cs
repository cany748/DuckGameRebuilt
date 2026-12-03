// usage: SuppressGCTransition <FNA.dll>
// Marks short, non-blocking per-frame P/Invokes [SuppressGCTransition] in the published FNA.dll. Mono's
// native wrapper otherwise switches the thread into GC-safe mode around each call and copies its stack for
// the conservative scan, which costs more than many of these calls themselves. Only short calls that never
// block, wait for the GPU or call back into managed code are listed: Clear and SwapBuffers wait for vsync
// and stay as they are.
using Mono.Cecil;

var targets = new (string TypeName, string[] Methods)[]
{
    ("Microsoft.Xna.Framework.Graphics.FNA3D", new[]
    {
        "FNA3D_DrawIndexedPrimitives", "FNA3D_DrawPrimitives", "FNA3D_SetViewport", "FNA3D_SetScissorRect",
        "FNA3D_SetBlendState", "FNA3D_SetDepthStencilState", "FNA3D_ApplyRasterizerState", "FNA3D_VerifySampler",
        "FNA3D_VerifyVertexSampler", "FNA3D_ApplyVertexBufferBindings", "FNA3D_SetRenderTargets",
        "FNA3D_SetVertexBufferData", "FNA3D_SetIndexBufferData", "FNA3D_ApplyEffect",
        "FNA3D_BeginPassRestore", "FNA3D_EndPassRestore", "FNA3D_SetEffectTechnique",
    }),
    ("SDL2.SDL", new[]
    {
        "SDL_GameControllerGetButton", "SDL_GameControllerGetAxis", "SDL_GameControllerGetAttached",
        "SDL_JoystickInstanceID", "SDL_NumJoysticks",
    }),
    ("FAudio", new[]
    {
        "FAudioVoice_SetVolume", "FAudioSourceVoice_SetFrequencyRatio", "FAudioSourceVoice_GetState",
    }),
};

string path = args[0];
var resolver = new DefaultAssemblyResolver();
resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
using var assembly = AssemblyDefinition.ReadAssembly(new MemoryStream(File.ReadAllBytes(path)),
    new ReaderParameters { AssemblyResolver = resolver });
ModuleDefinition module = assembly.MainModule;

AssemblyNameReference runtime = module.AssemblyReferences.First(r => r.Name == "System.Runtime");
var attributeType = new TypeReference("System.Runtime.InteropServices", "SuppressGCTransitionAttribute", module, runtime);
var constructor = new MethodReference(".ctor", module.TypeSystem.Void, attributeType) { HasThis = true };

int marked = 0;
foreach (var (typeName, methods) in targets)
{
    TypeDefinition type = module.GetType(typeName)
        ?? throw new Exception($"{typeName} class not found");
    foreach (MethodDefinition method in type.Methods)
    {
        if (!method.IsPInvokeImpl || Array.IndexOf(methods, method.Name) < 0)
            continue;
        if (method.CustomAttributes.Any(a => a.AttributeType.Name == "SuppressGCTransitionAttribute"))
            continue;
        method.CustomAttributes.Add(new CustomAttribute(constructor));
        marked++;
    }
    int found = type.Methods
        .Where(m => m.IsPInvokeImpl && Array.IndexOf(methods, m.Name) >= 0)
        .Select(m => m.Name).Distinct().Count();
    if (found < methods.Length)
        throw new Exception($"{typeName}: only {found} of {methods.Length} listed methods found");
}
assembly.Write(path);
// The bundled Cecil can't carry portable PDBs over, and a PDB that no longer matches is of no use.
File.Delete(Path.ChangeExtension(path, ".pdb"));
Console.WriteLine($"SuppressGCTransition: {marked} methods marked");
