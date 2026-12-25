// A janela auxiliar recebe um brush de backdrop do compositor do Windows.
// Nenhuma captura/leitura de pixels: a GPU compõe o fundo e o desfoque.
#include <windows.h>
#include <unknwn.h>
#include <dwmapi.h>
#include <d2d1effects.h>
#include <DispatcherQueue.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Foundation.Collections.h>
#include <winrt/Windows.Graphics.Effects.h>
#include <winrt/Windows.System.h>
#include <winrt/Windows.UI.Composition.h>
#include <winrt/Windows.UI.Composition.Desktop.h>
#include <windows.ui.composition.interop.h>
#include <windows.graphics.effects.interop.h>
#include <memory>
#include <vector>
#include <cwchar>

namespace wf = winrt::Windows::Foundation;
namespace we = winrt::Windows::Graphics::Effects;
namespace ae = ABI::Windows::Graphics::Effects;
namespace wc = winrt::Windows::UI::Composition;
namespace ws = winrt::Windows::System;

// Metadados do GaussianBlur do Direct2D para o grafo de efeitos do compositor.
// Todos os valores são propriedades já documentadas do efeito nativo.
struct GaussianBlur : winrt::implements<GaussianBlur, we::IGraphicsEffect, we::IGraphicsEffectSource, ae::IGraphicsEffectD2D1Interop>
{
    winrt::hstring name{L"Blur"};
    we::IGraphicsEffectSource source{nullptr};
    explicit GaussianBlur(we::IGraphicsEffectSource const& s) : source(s) {}
    winrt::hstring Name() { return name; }
    void Name(winrt::hstring const& value) { name = value; }

    HRESULT STDMETHODCALLTYPE GetEffectId(GUID* id) noexcept override
    {
        if (!id) return E_POINTER;
        *id = CLSID_D2D1GaussianBlur;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE GetNamedPropertyMapping(LPCWSTR property, UINT* index, ae::GRAPHICS_EFFECT_PROPERTY_MAPPING* mapping) noexcept override
    {
        if (!property || !index || !mapping) return E_POINTER;
        if (wcscmp(property, L"BlurAmount") == 0) *index = D2D1_GAUSSIANBLUR_PROP_STANDARD_DEVIATION;
        else if (wcscmp(property, L"Optimization") == 0) *index = D2D1_GAUSSIANBLUR_PROP_OPTIMIZATION;
        else if (wcscmp(property, L"BorderMode") == 0) *index = D2D1_GAUSSIANBLUR_PROP_BORDER_MODE;
        else return E_INVALIDARG;
        *mapping = ae::GRAPHICS_EFFECT_PROPERTY_MAPPING_DIRECT;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE GetPropertyCount(UINT* count) noexcept override
    {
        if (!count) return E_POINTER;
        *count = 3;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE GetProperty(UINT index, ABI::Windows::Foundation::IPropertyValue** value) noexcept override
    {
        if (!value) return E_POINTER;
        *value = nullptr;
        try
        {
            wf::IInspectable boxed{nullptr};
            switch (index)
            {
                case D2D1_GAUSSIANBLUR_PROP_STANDARD_DEVIATION: boxed = wf::PropertyValue::CreateSingle(0.0f); break;
                case D2D1_GAUSSIANBLUR_PROP_OPTIMIZATION: boxed = wf::PropertyValue::CreateUInt32(D2D1_GAUSSIANBLUR_OPTIMIZATION_BALANCED); break;
                case D2D1_GAUSSIANBLUR_PROP_BORDER_MODE: boxed = wf::PropertyValue::CreateUInt32(D2D1_BORDER_MODE_HARD); break;
                default: return E_BOUNDS;
            }
            *value = boxed.as<ABI::Windows::Foundation::IPropertyValue>().detach();
            return S_OK;
        }
        catch (...) { return winrt::to_hresult(); }
    }
    HRESULT STDMETHODCALLTYPE GetSource(UINT index, ae::IGraphicsEffectSource** value) noexcept override
    {
        if (!value) return E_POINTER;
        *value = nullptr;
        if (index != 0) return E_BOUNDS;
        winrt::copy_to_abi(source, *reinterpret_cast<void**>(value));
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE GetSourceCount(UINT* count) noexcept override
    {
        if (!count) return E_POINTER;
        *count = 1;
        return S_OK;
    }
};

// A WinForms tem uma única thread STA. O dispatcher é compartilhado entre
// monitores e mantém-se até o fim dessa thread (não recriar a cada abertura).
void EnsureDispatcher()
{
    static thread_local bool initialized = false;
    static thread_local ws::DispatcherQueueController controller{nullptr};
    if (!initialized)
    {
        winrt::init_apartment(winrt::apartment_type::single_threaded);
        initialized = true;
    }
    if (!ws::DispatcherQueue::GetForCurrentThread())
    {
        DispatcherQueueOptions options{sizeof(DispatcherQueueOptions), DQTYPE_THREAD_CURRENT, DQTAT_COM_NONE};
        winrt::check_hresult(CreateDispatcherQueueController(options,
            reinterpret_cast<ABI::Windows::System::IDispatcherQueueController**>(winrt::put_abi(controller))));
    }
}

struct BlurWindow
{
    wc::Compositor compositor{nullptr};
    wc::Desktop::DesktopWindowTarget target{nullptr};
    wc::SpriteVisual visual{nullptr};
    wc::CompositionEffectFactory factory{nullptr};
    wc::CompositionEffectBrush brush{nullptr};

    explicit BlurWindow(HWND hwnd)
    {
        // Habilita backdrop na janela auxiliar, não na janela principal da Ilhota.
        BOOL enabled = TRUE;
        winrt::check_hresult(DwmSetWindowAttribute(hwnd, DWMWA_USE_HOSTBACKDROPBRUSH, &enabled, sizeof(enabled)));
        EnsureDispatcher();
        compositor = wc::Compositor();
        auto interop = compositor.as<ABI::Windows::UI::Composition::Desktop::ICompositorDesktopInterop>();
        winrt::check_hresult(interop->CreateDesktopWindowTarget(hwnd, TRUE,
            reinterpret_cast<ABI::Windows::UI::Composition::Desktop::IDesktopWindowTarget**>(winrt::put_abi(target))));
        auto effect = winrt::make<GaussianBlur>(wc::CompositionEffectSourceParameter(L"Desktop"));
        factory = compositor.CreateEffectFactory(effect, std::vector<winrt::hstring>{L"Blur.BlurAmount"});
        brush = factory.CreateBrush();
        brush.SetSourceParameter(L"Desktop", compositor.CreateHostBackdropBrush());
        visual = compositor.CreateSpriteVisual();
        visual.RelativeSizeAdjustment({1.0f, 1.0f});
        visual.Brush(brush);
        target.Root(visual);
    }

    void SetAmount(int percent)
    {
        if (percent < 1 || percent > 100) winrt::throw_hresult(E_INVALIDARG);
        // 0% desliga a janela no C#. 1–100% variam o raio nativo até 30 DIP.
        brush.Properties().InsertScalar(L"Blur.BlurAmount", percent * 0.3f);
    }

    ~BlurWindow() noexcept
    {
        try { if (target) target.Root(nullptr); } catch (...) {}
        try { if (visual) visual.Close(); } catch (...) {}
        try { if (brush) brush.Close(); } catch (...) {}
        try { if (factory) factory.Close(); } catch (...) {}
        try { if (target) target.Close(); } catch (...) {}
        try { if (compositor) compositor.Close(); } catch (...) {}
    }
};

// Fronteira C ABI: o C# apenas mantém o handle opaco e recebe HRESULT.
extern "C" __declspec(dllexport) HRESULT __stdcall IlhotaBlurCreate(HWND hwnd, int percent, void** result) noexcept
{
    if (!result) return E_POINTER;
    *result = nullptr;
    try
    {
        if (!IsWindow(hwnd) || percent < 1 || percent > 100) return E_INVALIDARG;
        auto state = std::make_unique<BlurWindow>(hwnd);
        state->SetAmount(percent);
        *result = state.release();
        return S_OK;
    }
    catch (...) { return winrt::to_hresult(); }
}

extern "C" __declspec(dllexport) HRESULT __stdcall IlhotaBlurSetAmount(void* state, int percent) noexcept
{
    if (!state) return E_POINTER;
    try { static_cast<BlurWindow*>(state)->SetAmount(percent); return S_OK; }
    catch (...) { return winrt::to_hresult(); }
}

extern "C" __declspec(dllexport) void __stdcall IlhotaBlurDestroy(void* state) noexcept
{
    delete static_cast<BlurWindow*>(state);
}
