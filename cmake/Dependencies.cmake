# SPDX-License-Identifier: GPL-3.0-only
include(FetchContent)

FetchContent_Declare(
  nlohmann_json
  URL https://github.com/nlohmann/json/releases/download/v3.12.0/json.tar.xz
  URL_HASH SHA256=42f6e95cad6ec532fd372391373363b62a14af6d771056dbfc86160e6dfff7aa
  TLS_VERIFY TRUE
)
FetchContent_MakeAvailable(nlohmann_json)

set(gtest_force_shared_crt ON CACHE BOOL "Use the same MSVC runtime as WinTkaa")
set(BUILD_GMOCK OFF CACHE BOOL "Build only GoogleTest")
set(INSTALL_GTEST OFF CACHE BOOL "Do not install the test tooling")
FetchContent_Declare(
  googletest
  URL https://codeload.github.com/google/googletest/tar.gz/refs/tags/v1.17.0
  URL_HASH SHA256=65fab701d9829d38cb77c14acdc431d2108bfdbf8979e40eb8ae567edf10b27c
  TLS_VERIFY TRUE
)
FetchContent_MakeAvailable(googletest)
