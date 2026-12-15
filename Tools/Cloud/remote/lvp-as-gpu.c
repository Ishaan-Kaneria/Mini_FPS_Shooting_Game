/* Studio only, for pictures of a built player without a graphics card: hands Mesa's software Vulkan driver (lavapipe) through
   unchanged, except that it calls itself an integrated GPU, because Unity's player refuses a device of type CPU.
   gcc -shared -fPIC -o lvp-as-gpu.so lvp-as-gpu.c -ldl   (kesar-tour.sh builds it). Never shipped. */
#define _GNU_SOURCE
#include <dlfcn.h>
#include <stdint.h>
#include <string.h>
typedef void (*fn)(void);
typedef fn (*gipa)(void*, const char*);
typedef void (*props)(void*, uint32_t*);
static void* lib; static gipa get, getphys; static props p1, p2;
static void load(void) { if (lib) return; lib = dlopen("libvulkan_lvp.so", RTLD_NOW); if (!lib) lib = dlopen("/usr/lib/x86_64-linux-gnu/libvulkan_lvp.so", RTLD_NOW); if (lib) { get = (gipa)dlsym(lib, "vk_icdGetInstanceProcAddr"); getphys = (gipa)dlsym(lib, "vk_icdGetPhysicalDeviceProcAddr"); } }
static void one(void* d, uint32_t* o) { p1(d, o); o[4] = 1; }   /* VkPhysicalDeviceProperties.deviceType */
static void two(void* d, uint32_t* o) { p2(d, o); o[8] = 1; }   /* the same inside VkPhysicalDeviceProperties2 */
static fn wrap(const char* n, fn f)
{
    if (!f) return f;
    if (!strcmp(n, "vkGetPhysicalDeviceProperties")) { p1 = (props)f; return (fn)one; }
    if (!strcmp(n, "vkGetPhysicalDeviceProperties2") || !strcmp(n, "vkGetPhysicalDeviceProperties2KHR")) { p2 = (props)f; return (fn)two; }
    return f;
}
fn vk_icdGetInstanceProcAddr(void* i, const char* n) { load(); return get ? wrap(n, get(i, n)) : 0; }
fn vk_icdGetPhysicalDeviceProcAddr(void* i, const char* n) { load(); return getphys ? wrap(n, getphys(i, n)) : 0; }
int vk_icdNegotiateLoaderICDInterfaceVersion(uint32_t* v) { load(); if (!lib) return -3; int (*f)(uint32_t*) = (int (*)(uint32_t*))dlsym(lib, "vk_icdNegotiateLoaderICDInterfaceVersion"); return f ? f(v) : -3; }
