using System.Runtime.CompilerServices;

// 模块初始化器：在程序集第一个方法执行前挂载 Costura 的 AssemblyResolve，
// 这样单文件 exe 才能从内嵌的 costura.*.compressed 资源里解压加载依赖 DLL。
// （ilspy 反编译时丢失了原版 <Module> 的静态构造函数，这里补回）
internal static class RwxModuleInit
{
	[ModuleInitializer]
	internal static void Init()
	{
		Costura.AssemblyLoader.Attach();
	}
}
