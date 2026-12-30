#!/bin/bash
# Private AArch64 Mali profile for the confirmed ArkOS4Clone image.
# No links or configuration changes are made in the firmware.
pc_clone_sha() {
    local digest
    [[ -r $1 && -s $1 ]] || return 1
    if command -v sha256sum >/dev/null; then
        digest=$(sha256sum <"$1") || return 1
    else
        digest=$(busybox sha256sum <"$1") || return 1
    fi
    [[ ${digest%% *} == "$2" ]]
}

pc_clone_kbase() {
    python3 -I -S -B - 2>/dev/null <<'PY'
import fcntl, os, struct
fd = os.open('/dev/mali0', os.O_RDWR | os.O_CLOEXEC)
try:
    version = fcntl.ioctl(fd, 0xc0048000, struct.pack('=HH', 11, 7))
    print('%d.%d' % struct.unpack('=HH', version))
finally:
    os.close(fd)
PY
}

pc_clone_profile() {
    local kernel=$1 video=$2 image=$3 abi
    [[ $kernel == 4.4.189 || $kernel == 4.4.189-* || $kernel == 4.4.189+* ]] || return 1
    [[ ${video,,} == kmsdrm ]] || return 1
    if [[ -r $image && -s $image ]]; then
        pc_clone_sha "$image" f98abef15a14ec8cd68d438e2a42db61cf848b5b4aa14d550aa44bec32eda208 || return 1
    else
        [[ ${CFW_NAME:-} == ArkOS4Clone && ${CFW_VERSION:-} == 20261008 ]] || return 1
    fi
    abi=$(pc_clone_kbase) || abi=
    printf 'PORTLANDIA_KBASE=%s\n' "${abi:-unavailable}"
    [[ -z $abi || $abi == 11.7 ]]
}

pc_clone_mali64() {
    local lib="$1/compat/rk3326/libMali.so"
    if ! pc_clone_sha "$lib" 2a067ea38256c3de139b2a5396d3101f7c7777b1e19d59017b2c02172500d0ea; then
        printf 'Falta la biblioteca Mali 11.7 de ArkOS4Clone o está dañada. Revisa %s\n' "$lib" >&2
        return 1
    fi
    printf '%s\n' "$lib"
}
