# Segurança

## Como o Layerfold mexe no sistema

- Não injeta código em outros programas e não pede administrador.
- Só altera chaves do registro do usuário (`HKEY_CURRENT_USER`) e propriedades de janelas por APIs públicas do Windows.
- Guarda os valores originais em `%APPDATA%\Layerfold` antes de mudar e os restaura ao desligar, reverter, sair ou após queda.
- Não envia dados pessoais. A única comunicação de rede é baixar ícones dos sites dos apps na página **Apps** (só o endereço do site do app é enviado) e abrir links que você clicar.

## Encontrou uma falha?

Por favor, **não abra uma issue pública** para falhas de segurança. Use a aba **Security › Report a vulnerability** deste repositório (aviso privado do GitHub) com:

- versão do Layerfold e do Windows (Configurações › Sistema › Sobre);
- passos para reproduzir;
- o que você esperava e o que aconteceu.

Responderemos assim que possível.
