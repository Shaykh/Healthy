<#import "template.ftl" as layout>
<@layout.registrationLayout displayMessage=true; section>
    <#if section = "header">
        ${msg("smsPhoneTitle")}
    <#elseif section = "form">
        <form id="kc-sms-phone-form" class="${properties.kcFormClass!}" action="${url.loginAction}" method="post">
            <div class="${properties.kcFormGroupClass!}">
                <label for="phone" class="${properties.kcLabelClass!}">${msg("smsPhoneLabel")}</label>
                <input id="phone" name="phone" type="tel" class="${properties.kcInputClass!}" autofocus autocomplete="tel"
                       inputmode="tel" placeholder="+225 07 00 00 00 00" value="${(phone!'')}" />
            </div>
            <div id="kc-form-buttons" class="${properties.kcFormGroupClass!}">
                <input class="${properties.kcButtonClass!} ${properties.kcButtonPrimaryClass!} ${properties.kcButtonBlockClass!} ${properties.kcButtonLargeClass!}"
                       type="submit" value="${msg("smsSendCode")}" />
            </div>
        </form>
    </#if>
</@layout.registrationLayout>
