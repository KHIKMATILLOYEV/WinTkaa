# SPDX-License-Identifier: GPL-3.0-only
add_executable(WinTkaa.Core Main.cpp)
set_target_properties(WinTkaa.Core PROPERTIES
  CXX_STANDARD 23
  CXX_STANDARD_REQUIRED ON
  CXX_EXTENSIONS OFF
)
if(MSVC)
  target_compile_options(WinTkaa.Core PRIVATE /W4 /WX /permissive- /utf-8)
else()
  target_compile_options(WinTkaa.Core PRIVATE -Wall -Wextra -Wpedantic -Werror)
endif()
