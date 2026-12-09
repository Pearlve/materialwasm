// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

import { dotnet } from './_framework/dotnet.js'

// The browser has no environment, so the page supplies one.
globalThis.__env = {
    APP_NAME: 'WasmOpen',
    BUILD: 'spike',
};

const { setModuleImports, getAssemblyExports, getConfig } = await dotnet
    .withApplicationArguments()
    .create();

setModuleImports('main.js', {
    dom: {
        append: (selector, text) => {
            const node = document.querySelector(selector);
            if (node) node.textContent += text + '\n';
        }
    },
    env: {
        read: () => Object.entries(globalThis.__env ?? {})
            .map(([key, value]) => `${key}=${value}`)
            .join('\n')
    }
});

const config = getConfig();
await getAssemblyExports(config.mainAssemblyName);

// Runs Program.Main and keeps the runtime alive for later calls.
await dotnet.runMain();
