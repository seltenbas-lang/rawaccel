    // Test build only: keeps what the app sends in memory instead of calling the kernel driver.
    // The build step in .github/workflows/build-gui.yml swaps this in for io_control in rawaccel-io.hpp.
    inline void io_control(DWORD code, void* in, DWORD in_size, void* out, DWORD out_size)
    {
        static std::byte* data = nullptr;
        static DWORD size = 0;

        if (code == GET_VERSION) {
            *static_cast<version_t*>(out) = version;
        }
        else if (code == WRITE) {
            Sleep(100);
            auto* copy = new std::byte[in_size];
            memcpy(copy, in, in_size);
            delete[] data;
            data = copy;
            size = in_size;
        }
        else if (data == nullptr) {
            *static_cast<io_base*>(out) = {};
        }
        else {
            memcpy(out, data, out_size < size ? out_size : size);
        }
    }

