// SPDX-License-Identifier: GPL-3.0-only
#include <iostream>

#if !defined(_M_X64) && !defined(__x86_64__)
#error WinTkaa.Core requires an x64 target.
#endif

int main()
{
    std::cout << "WinTkaa.Core M02\n";
    return 0;
}
