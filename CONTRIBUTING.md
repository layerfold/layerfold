# Como contribuir

Obrigado pelo interesse no Layerfold! Algumas regras para manter o projeto seguro e fácil de manter.

## Antes de começar

- Para bugs e ideias, abra uma [issue](../../issues/new/choose) usando os modelos (eles pedem a versão e o build do Windows).
- Para mudanças grandes, converse numa issue antes de abrir o pull request.

## Regras do projeto

1. **Tudo reversível.** Qualquer mudança no sistema precisa guardar o valor original antes e restaurá-lo ao desligar o módulo, ao usar *Reverter tudo*, ao sair e após queda (veja `Restos` e `ValoresRegistro`).
2. **Sem injeção de código e sem administrador.** Só APIs públicas do Windows e chaves de `HKEY_CURRENT_USER`. Nunca gravar em arquivos do sistema.
3. **Leve.** Perto de 0% de CPU em repouso. Prefira ganchos de eventos filtrados por processo a varreduras constantes.
4. **Licenças.** O projeto é MIT: **não copie código GPL** (RoundedTB, TranslucentTB, ExplorerPatcher, Windhawk…). Estudar a ideia e escrever do zero é ok; registre a inspiração no `NOTICE.md`.
5. **Textos** ficam em `src/Layerfold.App/Recursos/Textos.pt-BR.xaml` (nada de texto fixo no código). Para um idioma novo, copie o arquivo como `Textos.<idioma>.xaml` e inclua o idioma em `Loc`.
6. **Pré-visualização fiel:** se um módulo muda o visual, a simulação em `PreviewDesktop` deve mostrar a mesma coisa.

## Compilar e testar

```powershell
dotnet test tests/Layerfold.Tests
dotnet publish src/Layerfold.App -c Release -r win-x64 -o dist
```

- `tools/Bancada` mede os módulos usando só janelas de teste criadas por ela mesma.
- Teste mudanças no sistema primeiro numa máquina virtual com Windows 10 quando possível.

## Pull requests

- Um assunto por PR, com descrição do que muda e de como testou (versão/build do Windows, escala de tela, monitores).
- Inclua capturas quando a interface mudar (`Layerfold.exe --capturas <pasta>` gera capturas sem copiar a tela).
