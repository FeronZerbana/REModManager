# REModManager (Multi-Game Mod Manager)

Gerenciador de mods multiplataforma e **multi-jogo** desenvolvido em **C# / .NET + Avalonia UI**, seguindo uma filosofia semelhante à do **Fluffy Mod Manager**: o usuário seleciona qual jogo deseja gerenciar, em vez de o aplicativo ficar restrito a um único título.

## Objetivo

Permitir o uso simultâneo e organizado de múltiplos mods baseados em `dinput8.dll` / `.asi` utilizando o **Ultimate ASI Loader** (x86 ou x64 conforme o jogo) como camada de carregamento por trás dos panos, com suporte a **seleção de jogo** e base preparada para evoluir futuramente para gestão de ativos (ex.: `.arc` no estilo do Fluffy Mod Manager).

> **Jogo inicial:** **Resident Evil 6 (PC / MT Framework 2.x)** será o primeiro título configurado e validado, mas toda a arquitetura deve ser desacoplada por perfis de jogo (`GameProfile`).

---

## Contexto Técnico do Ambiente

* **Executável alvo:** `BH6.exe` (32-bit / x86, machine `0x14c`).
* **Diretório do jogo:** `C:\Program Files (x86)\Steam\steamapps\common\Resident Evil 6`
* **DLLs padrão importadas por `BH6.exe` (candidatas a proxy):** `DINPUT8.dll`, `d3d9.dll`, `d3dx9_43.dll`, `WINMM.dll`, `VERSION.dll`, `MSVFW32.dll`, `AVIFIL32.dll`, `steam_api.dll`.
* **Mod `dinput8.dll` atual detectado no jogo:** Resident Evil 6 Gore Restoration Mod (`dinput8.dll`, `re6_goremod.log`, `re6_gore_deaths.ini`).
* **Importante:** o Ultimate ASI Loader deve ser sempre a versão **Win32 (32-bit)**, nunca x64.

---

## Arquitetura

1. **Camada de Definição de Jogos (`GameProfile`)**
   * Cada jogo suportado possui uma configuração própria: nome, executável, arquitetura (**x86** ou **x64**), DLL proxy recomendada (ex.: `dinput8.dll`, `version.dll`, `winmm.dll`), pasta de scripts/plugins (`scripts\`, `plugins\`) e, futuramente, raízes de ativos.
   * Permite adicionar novos jogos sem alterar o núcleo do gerenciador.

2. **Camada de Injeção (Backend)**
   * **Ultimate ASI Loader** (x86 ou x64, selecionado automaticamente conforme a arquitetura do jogo) instalado na raiz do executável.
   * Mods gerenciados ficam isolados na biblioteca do manager (separados por jogo) e, ao serem ativados, são implantados na pasta `scripts\` como `.asi`.
   * Suporte opcional a *chain loading* via `<dllname>Hooked.dll` (ex.: `dinput8Hooked.dll`) caso algum mod exija atuar diretamente como proxy da DLL original.

3. **Camada de Aplicação (C# / .NET + Avalonia UI)**
   * Interface desktop multiplataforma (Windows / Linux via Proton-Wine) com **seletor de jogo**.
   * Biblioteca de mods fora da pasta da Steam para evitar sobrescritas acidentais e facilitar backup.
   * Logs, configurações (`.ini`) e estados salvos em arquivos de fácil inspeção.

---

## Escopo do MVP (Fase 1 — Multi-Jogo + Mods DLL / ASI)

- [ ] **Seleção de jogo** (inspirada no Fluffy Mod Manager) com `GameProfile` configurável, começando pelo **Resident Evil 6**.
- [ ] Configuração do caminho da instalação de cada jogo (com detecção automática da pasta Steam no Windows).
- [ ] Verificação e instalação/atualização do **Ultimate ASI Loader** correto (x86 ou x64 conforme o jogo).
- [ ] Importação de mods `.dll` / `.asi` (com opção de converter `dinput8.dll` de mods comuns para `.asi` na pasta `scripts\`).
- [ ] Toggle visual de ativar/desativar mods individuais.
- [ ] Controle de prioridade / ordem de carregamento.
- [ ] Acesso rápido aos arquivos de configuração (`.ini`) e visualização de logs (`.log`).
- [ ] Alerta básico de conflitos (ex.: mais de um mod exigindo `<dllname>Hooked.dll` ou registro manual/manifesto de endereços/hooks conhecidos no executável).

---

## Roadmap Futuro

* **Fase 2 — Perfis e Diagnóstico Avançado:**
  * Perfis/presets de mods ativos (ex.: *Campanha*, *Mercenários*, *Vanilla*).
  * Manifesto JSON opcional por mod declarando hooks/patches em `BH6.exe` para detecção automática de colisões em memória.
* **Fase 3 — Gestão de Ativos (`.arc` / estilo Fluffy Mod Manager):**
  * Leitura de `modinfo.ini`, imagens de preview e estrutura `nativePC\arc\DX9\...`.
  * Compatibilidade com a biblioteca em `RE6Modding\Outfits`.
  * Backup/restauração automática de `.arc` vanilla e detecção de conflitos de arquivo.

---

## Status

**Registrado / Planejamento inicial** (2026-12-28).
